# Architecture in Diagrams

A visual companion to [`PROJECT_TEMPLATE.md`](./PROJECT_TEMPLATE.md). Every diagram is Mermaid — it renders automatically on GitHub and in VS Code's markdown preview (`Cmd+Shift+V`).

Same case study as the main guide: **an admin creates `jane@ibt.edu`, Jane logs in with a magic link, the app shows "Welcome, Jane".**

---

## 1. The Solution at a Glance

What each project is, in one picture. Frontend analogies in *italics*.

```mermaid
graph TB
    subgraph CLIENT["🖥️ ibt-client — React 19 + Vite + TS"]
        RQ["TanStack Query<br/><i>server state</i>"]
        AX["axios instance<br/><i>Bearer token interceptor</i>"]
        ZU["zustand<br/><i>auth/UI state</i>"]
    end

    subgraph BACKEND["⚙️ .NET 8 Backend"]
        API["<b>IBT.API</b><br/>Controllers · Middleware · Program.cs<br/><i>like Express: URLs in, JSON out</i>"]
        APP["<b>IBT.Application</b><br/>Commands · Queries · Validators · DTOs<br/><i>like Redux reducers + Zod schemas</i>"]
        INFRA["<b>IBT.Infrastructure</b><br/>TokenService · EmailService · CurrentUserService<br/><i>like your lib/ folder: adapters to the outside</i>"]
        DATA["<b>IBT.Data</b><br/>AppDbContext · entity config · seed<br/><i>like Prisma: schema + client</i>"]
        DOMAIN["<b>IBT.Domain</b><br/>Entities · Enums<br/><i>like your types/ folder — imports NOTHING</i>"]
    end

    DB[("SQLite<br/>ibt.db")]
    SMTP["📧 Email provider<br/>(dev: console log)"]

    AX -->|"HTTP + JWT"| API
    API --> APP
    API --> INFRA
    API --> DATA
    APP --> DOMAIN
    INFRA --> APP
    INFRA --> DATA
    DATA --> APP
    DATA --> DOMAIN
    DATA --> DB
    INFRA --> SMTP

    style API fill:#4a90d9,color:#fff
    style APP fill:#7b68ee,color:#fff
    style INFRA fill:#e67e22,color:#fff
    style DATA fill:#27ae60,color:#fff
    style DOMAIN fill:#8e44ad,color:#fff
```

---

## 2. The Dependency Rule (Clean Architecture "onion")

Arrows = "is allowed to import". Notice everything points inward, and Domain points nowhere. This is why you can swap SQLite→Postgres or the console email→SendGrid without touching business logic.

```mermaid
graph LR
    subgraph OUTER["Outer ring — replaceable details"]
        API2["IBT.API<br/>(HTTP)"]
        INFRA2["IBT.Infrastructure<br/>(email, JWT)"]
        DATA2["IBT.Data<br/>(database)"]
    end
    subgraph MIDDLE["Business rules"]
        APP2["IBT.Application"]
    end
    subgraph CORE["Pure core"]
        DOM2["IBT.Domain"]
    end

    API2 --> APP2
    API2 --> INFRA2
    API2 --> DATA2
    INFRA2 --> APP2
    DATA2 --> APP2
    APP2 --> DOM2
    DATA2 --> DOM2
    INFRA2 --> DOM2

    style CORE fill:#8e44ad,color:#fff
    style MIDDLE fill:#7b68ee,color:#fff
```

**How the inner layer still "uses" the database without importing it** — dependency inversion (the React Context trick):

```mermaid
graph LR
    subgraph APP3["IBT.Application (inner — defines the contract)"]
        H["CreateUserHandler<br/><i>constructor asks for…</i>"]
        I1["«interface»<br/>IApplicationDbContext"]
        I2["«interface»<br/>IEmailService"]
        I3["«interface»<br/>ICurrentUserService"]
        I4["«interface»<br/>ITokenService"]
    end
    subgraph OUTER3["Outer layers (fulfill the contract)"]
        C1["AppDbContext<br/>(IBT.Data)"]
        C2["EmailService<br/>(Infrastructure)"]
        C3["CurrentUserService<br/>(Infrastructure)"]
        C4["TokenService<br/>(Infrastructure)"]
    end
    DI["DependancyInjection.cs<br/><i>the Provider tree:<br/>'whoever asks for IEmailService<br/>gets EmailService'</i>"]

    H --> I1
    H --> I3
    C1 -.implements.-> I1
    C2 -.implements.-> I2
    C3 -.implements.-> I3
    C4 -.implements.-> I4
    DI -.wires.-> C1 & C2 & C3 & C4
```

---

## 3. Life of a Request (every API call, always this path)

```mermaid
flowchart TD
    A["axios request from React<br/>Authorization: Bearer &lt;jwt&gt;"] --> B["ExceptionHandlingMiddleware<br/><i>global try/catch — the Error Boundary</i>"]
    B --> C["CORS check<br/><i>is this origin allowed?</i>"]
    C --> D["Authentication<br/><i>verify JWT signature + expiry,<br/>attach user to request</i>"]
    D -->|invalid/missing| D401["⛔ 401 Unauthorized"]
    D -->|valid| E["Authorization<br/><i>[Authorize] / 'SysAdmin' policy<br/>checks the roles bitmask</i>"]
    E -->|not allowed| E403["⛔ 403 Forbidden"]
    E --> F["Controller<br/><i>parse JSON body → Command/Query object<br/>then _sender.Send(...) — like dispatch()</i>"]
    F --> G["LoggingBehavior<br/><i>log request + user</i>"]
    G --> H["PerformanceBehavior<br/><i>start stopwatch (warn if &gt;500ms)</i>"]
    H --> I["ValidationBehavior<br/><i>run FluentValidation rules (the 'Zod' step)</i>"]
    I -->|"rules fail"| I400["ValidationException<br/>→ ⛔ 400 + field errors"]
    I -->|"rules pass"| J["Handler<br/><i>THE business logic —<br/>the only step you usually write</i>"]
    J --> K["AppDbContext (EF Core)<br/><i>LINQ → SQL, soft-delete filter<br/>auto-applied, UpdatedAt auto-stamped</i>"]
    K --> L[("SQLite")]
    L --> K --> J
    J --> M["Result&lt;T&gt; / DTO"]
    M --> N["Controller returns JSON<br/>{ success, data, message }"]
    N --> O["✅ React: react-query caches it"]

    I400 --> B
    style J fill:#7b68ee,color:#fff
    style B fill:#c0392b,color:#fff
```

---

## 4. Case Study Part A — Admin Creates Jane (`POST /api/users`)

Every participant is a real file in this repo.

```mermaid
sequenceDiagram
    autonumber
    participant R as React app<br/>(useMutation)
    participant MW as Middleware pipeline<br/>(Program.cs order)
    participant CT as UserController.cs
    participant MB as MediatR pipeline<br/>(Behaviors)
    participant V as CreateUserValidator<br/>(in CreateUser.cs)
    participant H as CreateUserHandler<br/>(in CreateUser.cs)
    participant DB as AppDbContext.cs<br/>(IBT.Data)

    R->>MW: POST /api/users { email:"jane@ibt.edu", roles:"Teacher", ... }
    MW->>MW: try/catch ▸ CORS ▸ verify admin's JWT ▸ [Authorize] ✓
    MW->>CT: routed by [Route("api/[controller]")]
    CT->>MB: _sender.Send(new CreateUserCommand(...))
    Note over CT,MB: like dispatch({type:'CREATE_USER', payload})
    MB->>V: ValidationBehavior finds the validator by type
    V->>DB: async rule: any user with this email already?
    DB-->>V: no ✓
    V-->>MB: all rules pass
    MB->>H: forward to the one matching handler
    H->>H: parse "Teacher" → roles bitmask (int)
    H->>DB: Users.Add(user); SaveChangesAsync()
    Note over DB: BaseEntity sets Guid Id + CreatedAt<br/>row INSERTed into SQLite
    DB-->>H: saved
    H-->>CT: Result<UserDto>.Ok(dto, "User created successfully.")
    CT-->>R: 201 Created { success:true, data:{...} }
    R->>R: queryClient.invalidateQueries(['users'])<br/>→ user list refetches

    rect rgb(255, 235, 235)
        Note over V,R: ❌ Failure path: email taken →<br/>ValidationException → ExceptionHandlingMiddleware →<br/>400 { errors: { Email: ["Email already in use."] } }<br/>Handler never runs.
    end
```

---

## 5. Case Study Part B — Magic-Link Login (no passwords exist)

```mermaid
sequenceDiagram
    autonumber
    actor J as Jane
    participant R as React app
    participant A as IBT.API
    participant T as TokenService.cs
    participant E as EmailService.cs<br/>(dev: logs to console!)
    participant DB as Database

    rect rgb(235, 243, 255)
        Note over J,DB: Step 1 — Request the link (SendMagicLink.cs)
        J->>R: types "jane@ibt.edu"
        R->>A: POST /api/auth/send-magic-link
        A->>DB: find user by email
        A->>T: generate magic-link JWT (15 min)
        A->>DB: store token + expiry on Jane's row
        A->>E: email the link
        A-->>R: "If an account exists, a magic link has been sent."
        Note over A,R: ⚠️ Same reply even if email doesn't exist —<br/>attackers can't probe which emails are registered
    end

    rect rgb(235, 255, 240)
        Note over J,DB: Step 2 — Click the link (VerifyMagicLink.cs)
        J->>R: clicks link → /verify?token=...
        R->>A: POST /api/auth/verify { token }
        A->>DB: token matches? not expired? user active?
        A->>DB: CLEAR the token (one-time use 🔥)
        A->>T: mint access token (15 min) + refresh token (7 days, 64 random bytes)
        A->>DB: store refresh token
        A-->>R: { accessToken, refreshToken, expiresAt }
        R->>R: store tokens; axios interceptor now adds<br/>Authorization: Bearer on every call
    end

    rect rgb(255, 250, 230)
        Note over J,DB: Step 3 — Silent renewal (RefreshToken.cs)
        R->>A: POST /api/auth/refresh { refreshToken }
        A->>DB: valid + not expired?
        A->>T: mint NEW access + NEW refresh token
        A->>DB: REPLACE old refresh token (rotation ♻️)
        A-->>R: fresh pair — user never sees a login screen
    end
```

### Token lifecycle as a state machine

```mermaid
stateDiagram-v2
    [*] --> LoggedOut
    LoggedOut --> LinkSent: POST /send-magic-link<br/>(magic token: 15 min, in DB)
    LinkSent --> LoggedOut: link expires unused
    LinkSent --> LoggedIn: POST /verify ✓<br/>magic token cleared,<br/>access (15m) + refresh (7d) issued
    LoggedIn --> LoggedIn: access token expires →<br/>POST /refresh rotates both tokens
    LoggedIn --> LoggedOut: POST /logout<br/>(refresh token cleared in DB)
    LoggedIn --> LoggedOut: refresh token expires (7 days idle)
```

---

## 6. Case Study Part C — "Welcome, Jane" (`GET /api/auth/me`)

The query flavor of CQRS: no validator, no `Result<T>` wrapper, read-only DB access.

```mermaid
sequenceDiagram
    autonumber
    participant R as React (useQuery(['me']))
    participant A as AuthController.cs
    participant CU as CurrentUserService.cs<br/>(Infrastructure)
    participant H as GetCurrentUserHandler<br/>(GetCurrentUser.cs)
    participant DB as AppDbContext

    R->>A: GET /api/auth/me (Bearer token)
    Note over A: JWT already verified by middleware —<br/>Jane's id/roles are attached to the request
    A->>H: Send(new GetCurrentUserQuery())
    H->>CU: who is calling?
    CU-->>H: UserId (read from JWT claims)
    H->>DB: Users.AsNoTracking().FirstOrDefault(id)
    Note over H,DB: AsNoTracking = read-only, faster.<br/>Soft-delete filter auto-appends "AND IsDeleted = 0"
    DB-->>H: Jane's row
    H-->>A: CurrentUserDto(id, email, fullName, roles...)
    A-->>R: 200 { fullName: "Jane Doe", roles: "User, Teacher", ... }
    R->>R: render "Welcome, Jane Doe" 🎉
```

---

## 7. CQRS — the Write path vs the Read path

```mermaid
flowchart LR
    C["Controller"] --> Q{Read or write?}

    Q -->|"WRITE (Command)"| CMD["CreateUserCommand<br/>UpdateUserCommand<br/>DeleteUserCommand"]
    CMD --> VAL["Validator runs<br/>(FluentValidation)"]
    VAL --> CH["Command Handler<br/>Add / Update / soft-delete<br/>+ SaveChangesAsync"]
    CH --> RES["returns Result&lt;T&gt;<br/>{ success, data, message, errors }"]

    Q -->|"READ (Query)"| QRY["GetUsersQuery<br/>GetUserByIdQuery<br/>GetCurrentUserQuery"]
    QRY --> QH["Query Handler<br/>AsNoTracking + .Select() projection<br/>(only needed columns leave the DB)"]
    QH --> RES2["returns DTO directly<br/>or PaginatedList&lt;T&gt;<br/>{ items, pageNumber, totalPages, totalCount }"]

    style CMD fill:#e67e22,color:#fff
    style QRY fill:#27ae60,color:#fff
```

---

## 8. How Errors Become HTTP Responses

One middleware translates every thrown exception into consistent JSON — handlers never think about status codes.

```mermaid
flowchart TD
    H["Any handler / validator"] -->|throws| X{Which exception?}
    X -->|"ValidationException<br/>(from ValidationBehavior)"| E400["400 Bad Request<br/>{ status:400, message:'Validation failed',<br/>errors:{ Email:['...'] } }"]
    X -->|"NotFoundException<br/>(entity id doesn't exist)"| E404["404 Not Found"]
    X -->|"ForbiddenAccessException"| E403["403 Forbidden"]
    X -->|"anything else (a bug)"| E500["500 Internal Server Error<br/>generic message to client 🙈<br/>full stack trace → server logs only"]

    E400 & E404 & E403 & E500 --> J["ExceptionHandlingMiddleware.cs<br/>serializes camelCase JSON"]
    J --> R["React: one error shape everywhere<br/>{ status, message, errors }"]

    style E500 fill:#c0392b,color:#fff
```

---

## 9. What `BaseEntity` Buys Every Table (soft delete + auto timestamps)

```mermaid
flowchart TD
    subgraph DELETE["DELETE /api/users/{id} — what 'delete' really does"]
        D1["DeleteUserHandler"] --> D2["user.IsDeleted = true<br/>user.DeletedAt = now<br/>user.DeletedBy = admin"]
        D2 --> D3["SaveChangesAsync<br/>(row UPDATEd, never DROPped)"]
    end

    subgraph READ["Every query, everywhere, forever after"]
        R1["_context.Users.Where(...)"] --> R2["Global query filter<br/>HasQueryFilter(u =&gt; !u.IsDeleted)"]
        R2 --> R3["SQL silently gets<br/>AND IsDeleted = 0<br/>→ Jane 'doesn't exist' anymore"]
    end

    subgraph SAVE["Every SaveChangesAsync"]
        S1["override in AppDbContext"] --> S2["any Modified BaseEntity →<br/>UpdatedAt = UtcNow (automatic)"]
    end

    subgraph ADMIN["Exception: admin/reporting screens"]
        U1["UnrestrictedAppDbContext<br/>(no filters — sees deleted rows)"]
    end

    DELETE --> READ
```

---

## 10. Entity Relationships (the data model)

`User` is the only table active today; the rest are defined in `Domain/Entities/` awaiting activation (add DbSet + config + migration). Simplified view of the main ones:

```mermaid
erDiagram
    USER ||--o{ DEPARTMENT : "heads"
    USER ||--o{ STUDENT_PARENT : "is parent/student in"
    USER ||--o{ PURCHASE_REQUEST : "requests"
    USER ||--o{ AUDIT_LOG : "performed"
    DEPARTMENT ||--o{ COURSE : "owns"
    DEPARTMENT ||--o| DEPARTMENT_BUDGET : "has"
    SEASON ||--o{ COURSE_OFFERING : "contains"
    COURSE ||--o{ COURSE_OFFERING : "offered as"
    COURSE_OFFERING ||--o{ CLASS : "split into"
    CLASS ||--o{ CLASS_SCHEDULE : "meets at"
    ROOM ||--o{ CLASS_SCHEDULE : "hosts"
    TIME_SLOT ||--o{ CLASS_SCHEDULE : "during"
    CLASS ||--o{ GRADE : "produces"
    COURSE_OFFERING ||--o{ EVAL_METHOD : "graded by"
    PURCHASE_REQUEST ||--o{ PURCHASE_REQUEST_ITEM : "lists"
    PURCHASE_REQUEST ||--o{ PURCHASE_REQUEST_APPROVAL : "approved via"

    USER {
        guid Id PK
        string Email UK "max 256, unique"
        string FirstName
        string LastName
        int Roles "[Flags] bitmask"
        bool IsActive
        string MagicLinkToken "nullable, one-time"
        string RefreshToken "nullable, rotated"
        bool IsDeleted "soft delete"
    }
```

### The `[Flags]` roles bitmask, visually

```
UserRole:   User=1   Teacher=2   Employee=4   SysAdmin=8   ...

Jane = User | Teacher        = 1 + 2     = 3   → stored as int 3
Admin = User | SysAdmin      = 1 + 8     = 9   → stored as int 9

check: (roles & Teacher) != 0   ↔   roles.HasFlag(UserRole.Teacher)
frontend analogy: roles: string[] compressed into one number
```

---

## 11. Startup — What Happens When the Server Boots

```mermaid
flowchart TD
    S["dotnet run → Program.cs"] --> A["AddApplicationServices()<br/><i>scan assembly: register ALL handlers +<br/>validators automatically (no manual list)</i>"]
    A --> B["AddInfrastructureServices(config)<br/><i>bind DbContext→SQLite and each<br/>interface→implementation (the Provider tree)</i>"]
    B --> C["Configure JWT Bearer<br/><i>issuer, audience, signature, zero clock-skew</i>"]
    C --> D["Authorization policies<br/><i>'SysAdmin' = roles bitmask HasFlag check</i>"]
    D --> E["CORS: allow localhost:3000 / 5173"]
    E --> F["EnsureCreated()<br/><i>⚠️ prototype shortcut — use Migrate() in real projects</i>"]
    F --> G["Build middleware pipeline<br/>(the ORDER in §3)"]
    G --> H["app.Run() — listening 🚀"]
```

---

## 12. Frontend ↔ Backend Contract Map

Which React hook talks to which backend file:

```mermaid
flowchart LR
    subgraph REACT["ibt-client (React)"]
        LQ["useQuery(['users', page, search])"]
        LM["useMutation(createUser)"]
        ME["useQuery(['me'])"]
        LOGIN["magic-link form + /verify page"]
        INT["axios interceptor<br/>(401 → refresh → retry)"]
    end

    subgraph ENDPOINTS["IBT.API endpoints"]
        E1["GET /api/users"]
        E2["POST /api/users"]
        E3["GET /api/auth/me"]
        E4["POST /api/auth/send-magic-link<br/>POST /api/auth/verify"]
        E5["POST /api/auth/refresh"]
    end

    subgraph HANDLERS["IBT.Application handlers"]
        H1["GetUsers.cs → PaginatedList&lt;UserDto&gt;"]
        H2["CreateUser.cs → Result&lt;UserDto&gt;"]
        H3["GetCurrentUser.cs → CurrentUserDto"]
        H4["SendMagicLink.cs / VerifyMagicLink.cs"]
        H5["RefreshToken.cs"]
    end

    LQ --> E1 --> H1
    LM --> E2 --> H2
    ME --> E3 --> H3
    LOGIN --> E4 --> H4
    INT --> E5 --> H5
```

---

## 13. Adding a New Feature — the Assembly Line

The repeatable recipe (full code in `PROJECT_TEMPLATE.md` §10 and the README's Department walkthrough):

```mermaid
flowchart TD
    S1["1️⃣ Domain<br/>Entities/Department.cs : BaseEntity<br/><i>≈ add the TypeScript type</i>"]
    S2["2️⃣ Application<br/>add DbSet to IApplicationDbContext<br/>Features/Departments/DTOs + Commands + Queries<br/><i>≈ action + Zod schema + reducer</i>"]
    S3["3️⃣ Data<br/>DbSet + config + HasQueryFilter in AppDbContext<br/>dotnet ef migrations add AddDepartment<br/><i>≈ edit schema.prisma + prisma migrate</i>"]
    S4["4️⃣ Infrastructure (only if external service needed)<br/>interface in Application → impl in Services/<br/>→ one AddScoped line<br/><i>≈ new Context + Provider</i>"]
    S5["5️⃣ API<br/>thin DepartmentsController: parse → Send → return<br/><i>≈ add the Express route</i>"]
    S6["✅ Done — NO registration needed:<br/>MediatR auto-discovers the handler,<br/>FluentValidation auto-discovers the validator"]

    S1 --> S2 --> S3 --> S4 --> S5 --> S6
    style S6 fill:#27ae60,color:#fff
```

---

## 14. Security Layers, Stacked

Every request must survive each gate, top to bottom:

```mermaid
flowchart TD
    REQ["Incoming request"] --> G1["🌐 CORS — only known frontend origins"]
    G1 --> G2["⏱️ Rate limiting — 5/min auth, 30/min API per IP → 429"]
    G2 --> G3["🔑 JWT — signature, expiry (zero clock-skew), issuer, audience"]
    G3 --> G4["👮 Authorization — [Authorize] + roles-bitmask policies"]
    G4 --> G5["🧹 Validation — FluentValidation before any logic runs"]
    G5 --> G6["🗄️ Data safety — soft-delete filter, unique email index,<br/>self-delete prevention, one-time magic links,<br/>refresh-token rotation, email-enumeration-proof replies"]
    G6 --> G7["🙈 Exception masking — 500s never leak internals"]
    G7 --> OK["Handler executes"]

    style OK fill:#27ae60,color:#fff
```
