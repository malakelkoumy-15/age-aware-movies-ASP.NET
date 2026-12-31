# Project Template Guide (for Frontend Developers)

This document explains our standard backend template **assuming you only know frontend** (React, TypeScript, npm). Every backend concept is mapped to something you already know, and every explanation uses **real code from this project** (a school management system called IBT).

The case study we'll follow through the whole document:

> **An admin opens the dashboard, creates a new teacher account (`jane@ibt.edu`), Jane logs in with a magic link (no password), and the app shows "Welcome, Jane".**

By the end you'll know exactly which file does what in that story.

---

## 0. Translation Dictionary — Backend words → Frontend words

Read this table first. It's 80% of the confusion gone.

| Backend term | The frontend thing it's most like |
|---|---|
| **.NET / C#** | Like TypeScript but compiled. `record`, `class`, `interface`, `async/await` all exist and mean almost the same thing. |
| **Solution (`.sln`)** | A **monorepo workspace** file. Lists which projects belong together. |
| **Project (`.csproj`)** | A **`package.json`** — one per folder, declares that folder's dependencies. |
| **NuGet package** | An **npm package** for C#. `MediatR` and `FluentValidation` are like installing libraries from npm. |
| **Controller** | An **Express route file** — or think "the code that answers when axios calls a URL". |
| **Middleware** | Exactly like **Express middleware** or an **axios interceptor**: code that runs on *every* request before/after the main logic. |
| **Entity** | A **TypeScript interface for a database row**. `User.cs` describes the `Users` table the way `interface User {}` describes an API object. |
| **DTO** (Data Transfer Object) | The **TypeScript type of a JSON response/request body**. What the API actually sends over the wire. |
| **EF Core / DbContext** | **Prisma**. You write `_context.Users.Where(...)` instead of SQL, exactly like `prisma.user.findMany(...)`. |
| **Migration** | **`prisma migrate`** — a versioned script that changes the database schema. |
| **Dependency Injection (DI)** | **React Context + Providers**. Instead of importing a concrete module, a class says "I need *something* that can send email" and the framework hands it one at runtime — like `useContext(EmailContext)`. |
| **MediatR (Command/Query/Handler)** | A **Redux dispatcher**. The controller `dispatch`es an action object (`CreateUserCommand`), and exactly one "reducer" (the Handler) processes it. |
| **FluentValidation** | **Zod / Yup** for the backend. Schema-style rules like `RuleFor(x => x.Email).NotEmpty().EmailAddress()`. |
| **JWT** | The token you already put in `Authorization: Bearer ...`. The backend section here is the code that *creates and verifies* it. |
| **`Task<T>`** | **`Promise<T>`**. `async Task<UserDto>` = `async (): Promise<UserDto>`. |
| **Namespace** | Roughly a **folder path used as import path**. `IBT.Application.Features.Users` ≈ `@/features/users`. |

---

## 1. The Big Picture — What the folders are

```
src/
  IBT.Domain/          # TypeScript "types" folder — the core data shapes (entities, enums)
  IBT.Application/     # The business logic — "what the app does" (like your features/ folder)
  IBT.Data/            # The Prisma layer — talks to the database
  IBT.Infrastructure/  # Adapters to the outside world — email, JWT tokens
  IBT.API/             # The Express-like layer — URLs, middleware, startup
  ibt-client/          # The React app (this one you know!)
```

### The one rule that shapes everything: dependencies point INWARD

```
API  ─────►  Application  ─────►  Domain
API  ─────►  Infrastructure ───►  Application, Data, Domain
```

`Domain` imports **nothing**. `Application` imports only `Domain`. This is called **Clean Architecture**, and the frontend analogy is:

> Your React components shouldn't `import axios` directly everywhere. Instead you make a `useUsers()` hook, and the component doesn't care whether the data comes from axios, fetch, or a mock. Clean Architecture is that same idea applied to the whole backend: **business logic never imports the database or HTTP — it talks to interfaces (contracts), and the outer layers plug in the real implementations.**

Why bother? Because you can swap SQLite for Postgres, or the fake email sender for SendGrid, by changing **one line** — no business logic touched. And you always know where a piece of code belongs (decision table in §10).

---

## 2. The Case Study, End to End (the 30,000-ft view)

When the admin's React app runs this:

```ts
// React side — ibt-client
await api.post('/api/users', {
  email: 'jane@ibt.edu',
  firstName: 'Jane',
  lastName: 'Doe',
  isActive: true,
  roles: 'Teacher',
});
```

…this is what happens on the backend, in order:

```
1. IBT.API/Middleware/ExceptionHandlingMiddleware.cs   ← try/catch wrapper around EVERYTHING
2. CORS check, JWT check ("is this admin logged in?")
3. IBT.API/Controllers/UserController.cs               ← the "route": receives the JSON
4.   → dispatches CreateUserCommand (like Redux dispatch)
5. IBT.Application/.../ValidationBehavior.cs           ← auto-runs the Zod-like rules
6. IBT.Application/Features/Users/Commands/CreateUser.cs ← THE ACTUAL LOGIC lives here
7.   → saves via IBT.Data/AppDbContext.cs              ← the "Prisma" layer writes to SQLite
8. Response flows back out as JSON: { success: true, data: {...}, message: "..." }
```

Now let's walk through each folder and see exactly where each of those steps lives.

---

## 3. `IBT.Domain` — The Types Folder

**Frontend analogy:** your `types/` or `models/` folder. Pure shapes, zero logic, zero imports from anywhere else.

### 3.1 `Entities/BaseEntity.cs` — the shape every table shares

```csharp
public abstract class BaseEntity
{
    public Guid Id { get; set; }                              // like id: string (a UUID)
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }                  // ? = nullable, same as TS
    public bool IsDeleted { get; set; }                       // soft delete flag
    public DateTime? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }
}
```

In TypeScript you'd write:

```ts
interface BaseEntity {
  id: string;
  createdAt: string;
  updatedAt: string | null;
  isDeleted: boolean;   // "deleted" rows are hidden, not destroyed
  deletedAt: string | null;
  deletedBy: string | null;
}
```

Every entity `extends` this, so **every database table automatically gets**: a UUID primary key, created/updated timestamps, and **soft delete** (when the admin "deletes" Jane, the row isn't destroyed — a flag flips, and the app pretends it's gone; see §5.2 for how it's hidden).

### 3.2 `Entities/User.cs` — Jane's row in the database

Case study: this file *is* Jane. Her email, name, roles, and the auth token columns used by the magic-link login (`MagicLinkToken`, `RefreshToken`). One `.cs` file per table, plain properties, no logic.

### 3.3 `Enums/` — the fixed lists

`UserRole.cs` is special — it's a `[Flags]` enum, meaning a user can hold **several roles at once**, stored as a single number:

```csharp
[Flags]
public enum UserRole { None = 0, User = 1, Teacher = 2, Employee = 4, SysAdmin = 8, ... }
```

Frontend analogy: instead of `roles: string[]`, it's a **bitmask** — `Teacher | Employee` = `2 + 4` = `6`, stored as the int `6` in the DB. That's why in our case study the admin sends `roles: "Teacher"` as a string and the backend parses it into this number. Plain enums (like `SeasonType`) are just regular one-choice enums, same as TS.

---

## 4. `IBT.Application` — The Business Logic (the most important layer)

**Frontend analogy:** this is your `features/` folder — but for behavior instead of UI. Everything the app *does* is a small file here. No HTTP, no SQL strings, no email libraries — just logic talking to contracts.

### 4.1 The Redux-like pattern: Command → Handler

Instead of a controller containing logic (the way an Express route often bloats up), every use case is an **action object** plus **one handler** that processes it. This library is called **MediatR**, and it works like Redux:

| Redux | MediatR (this backend) |
|---|---|
| `dispatch({ type: 'CREATE_USER', payload })` | `_sender.Send(new CreateUserCommand(...))` |
| Action object | `CreateUserCommand` — an immutable `record` |
| Reducer | `CreateUserHandler` |
| Middleware (redux-thunk, logger) | Pipeline Behaviors (§4.5) |

Two flavors, and this split is called **CQRS**:
- **Commands** = writes (create/update/delete). Return a `Result<T>` envelope.
- **Queries** = reads. Return data directly.

### 4.2 Case study part 1 — `Features/Users/Commands/CreateUser.cs`

This one file contains the *entire* "admin creates Jane" use case — three classes, always in this order:

```csharp
// ① The action object (like a typed Redux action + its payload)
public record CreateUserCommand(
    string Email, string FirstName, string LastName,
    bool IsActive, string Roles) : IRequest<Result<UserDto>>;
//                                 ^^^^^^^^ "when dispatched, this returns Result<UserDto>"

// ② The validation schema (this is the backend's Zod)
public class CreateUserValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserValidator(IApplicationDbContext context)
    {
        RuleFor(x => x.Email)
            .NotEmpty().EmailAddress()
            .MustAsync(BeUniqueEmail).WithMessage("Email already in use.");
        //  ^ async rule that checks the DATABASE — Zod can't do that!
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
    }
}

// ③ The reducer — the actual work
public class CreateUserHandler : IRequestHandler<CreateUserCommand, Result<UserDto>>
{
    private readonly IApplicationDbContext _context;   // the "Prisma client" (injected, §4.4)

    public async Task<Result<UserDto>> Handle(CreateUserCommand request, CancellationToken ct)
    {
        var user = new User {
            Email = request.Email.Trim().ToLower(),
            FirstName = request.FirstName.Trim(),
            // ...
        };
        _context.Users.Add(user);                 // ≈ prisma.user.create(...)
        await _context.SaveChangesAsync(ct);      // actually hits the database

        return Result<UserDto>.Ok(dto, "User created successfully.");
    }
}
```

Compare with the Zod schema you'd write on the frontend — it's the same mental model:

```ts
const createUserSchema = z.object({
  email: z.string().email(),
  firstName: z.string().min(1).max(100),
});
```

**Key magic:** you never call the validator yourself. The pipeline (§4.5) finds it by type and runs it automatically before the handler. If it fails, the handler never runs and the frontend gets a `400` with field errors.

### 4.3 Case study part 2 — `Features/Auth/Queries/GetCurrentUser.cs` (the file you have open)

After Jane logs in, the React app calls `GET /api/auth/me` to show "Welcome, Jane". This is the query that answers it — a **read**, so no validator, and it returns the DTO directly:

```csharp
public record GetCurrentUserQuery : IRequest<CurrentUserDto>;   // no payload needed

public class GetCurrentUserHandler : IRequestHandler<GetCurrentUserQuery, CurrentUserDto>
{
    private readonly IApplicationDbContext _context;     // "Prisma"
    private readonly ICurrentUserService _currentUser;   // "who is calling?" — from the JWT

    public async Task<CurrentUserDto> Handle(GetCurrentUserQuery request, CancellationToken ct)
    {
        var user = await _context.Users
            .AsNoTracking()                              // read-only = faster (skip change tracking)
            .FirstOrDefaultAsync(u => u.Id == _currentUser.UserId, ct)
            ?? throw new NotFoundException(...);         // becomes a 404 automatically (§4.6)

        return new CurrentUserDto(user.Id, user.Email, ...);
    }
}
```

The Prisma equivalent you'd recognize:

```ts
const user = await prisma.user.findFirst({ where: { id: currentUserId } });
if (!user) throw new NotFoundError();
```

Notice the handler never touches the HTTP request or reads the JWT itself — it asks `ICurrentUserService` "who's calling?". That's dependency inversion, explained next.

### 4.4 `Common/Interfaces/` — the contracts (this is the "React Context" trick)

The handler above needed two things: a database and the current user's identity. But `IBT.Application` is not allowed to import EF Core internals or HTTP stuff (the inward-dependency rule). So instead it defines **interfaces** — contracts that say *what* is needed, not *how*:

| Interface | The contract says… | Who fulfills it (outer layer) |
|---|---|---|
| `IApplicationDbContext` | "I need `Users`, `SaveChangesAsync()`…" | `IBT.Data/AppDbContext.cs` |
| `ICurrentUserService` | "Tell me the caller's id/email/roles" | `Infrastructure/Services/CurrentUserService.cs` (reads JWT claims) |
| `ITokenService` | "Make/verify JWTs and magic-link tokens" | `Infrastructure/Services/TokenService.cs` |
| `IEmailService` | "Send an email" | `Infrastructure/Services/EmailService.cs` |

Frontend analogy, literally:

```tsx
// You've done this in React: the component asks for a capability, not a module.
const email = useContext(EmailServiceContext);   // could be real, could be a mock
```

The handler's constructor parameters (`IApplicationDbContext context, ICurrentUserService currentUser`) are the backend version of `useContext` — the framework (**Dependency Injection**, wired up in §6 and §7.1) looks at what the constructor asks for and hands in the registered implementation. Swap the provider, everything downstream changes — no handler edited.

### 4.5 `Common/Behaviors/` — middleware for every dispatch

These wrap **every** command/query automatically, exactly like Redux middleware wraps every dispatch:

- **`ValidationBehavior.cs`** — finds validators for the incoming request, runs them, throws `ValidationException` if any rule fails. This is why handlers never see bad input.
- **`LoggingBehavior.cs`** — logs each request + which user made it (like a redux-logger).
- **`PerformanceBehavior.cs`** — times each request, logs a warning if it takes > 500 ms (find slow queries before users complain).

Add a new behavior once → it applies to every feature in the app.

### 4.6 `Common/Exceptions/` — throw here, becomes an HTTP status there

Handlers throw typed exceptions and *one* piece of middleware (§7.3) converts them to HTTP responses:

| You throw | Frontend receives |
|---|---|
| `ValidationException` | `400` + `{ errors: { Email: ["Email already in use."] } }` |
| `NotFoundException` | `404` |
| `ForbiddenAccessException` | `403` |
| any unexpected bug | `500` with a *generic* message (real error only in server logs — never leaked) |

### 4.7 `Common/Models/` — the response envelopes your frontend will consume

**`result.cs`** — every command returns this wrapper, so your React code can always rely on one shape:

```json
{ "success": true,  "data": { "id": "...", "email": "jane@ibt.edu" }, "message": "User created successfully." }
{ "success": false, "data": null, "message": "Email already in use." }
```

**`PaginatedList.cs`** — every list query returns `{ items, pageNumber, totalPages, totalCount }`, and the pagination happens **in SQL** (only 10 rows travel from the DB), not by slicing an array in memory.

### 4.8 `Features/` folder layout — vertical slices

Everything about one capability lives together (like a well-organized React `features/` folder):

```
Features/Users/
  DTOs/UserDtos.cs           # the JSON shapes (request/response "TypeScript types")
  Commands/CreateUser.cs     # one use case per file: command + validator + handler
  Commands/UpdateUser.cs
  Commands/DeleteUser.cs
  Queries/GetUsers.cs        # list with search + pagination
  Queries/GetUserById.cs
```

And here's the best part: **you never register anything**. Drop a new `Commands/PromoteUser.cs` file in, and MediatR + FluentValidation auto-discover the handler and validator by scanning the project. No central switchboard file to update (that's what `DependancyInjection.cs` sets up with `RegisterServicesFromAssembly`).

---

## 5. `IBT.Data` — The Prisma Layer

**Frontend analogy:** your `schema.prisma` + the generated client, in one place.

### 5.1 `AppDbContext.cs` — schema config + the client

```csharp
public class AppDbContext : DbContext, IApplicationDbContext   // fulfills the Application contract
{
    public DbSet<User> Users => Set<User>();   // ≈ declaring "model User" — becomes the Users table
```

`OnModelCreating` is where column rules live (in Prisma these would be `@unique`, `@db.VarChar(256)` annotations):

```csharp
modelBuilder.Entity<User>(entity =>
{
    entity.HasIndex(u => u.Email).IsUnique();              // @unique
    entity.Property(u => u.Email).HasMaxLength(256).IsRequired();
    entity.Property(u => u.Roles).HasConversion<int>();    // store the [Flags] enum as a number
    entity.Ignore(u => u.FullName);                        // computed in C#, not a real column
});
```

It also **seeds** a first admin (`admin@ibt.edu`) so a fresh database is immediately usable — like a Prisma `seed.ts`.

### 5.2 The two "invisible" behaviors (case study: deleting Jane)

**Soft delete filter.** When the admin deletes Jane, `DeleteUserCommand` just sets `IsDeleted = true`. This single line then hides her from *every* query in the whole app, automatically:

```csharp
modelBuilder.Entity<User>().HasQueryFilter(u => !u.IsDeleted);
```

Every `_context.Users.Where(...)` anywhere in the codebase silently gets `AND IsDeleted = 0` appended. No one can forget the check, because no one has to remember it. (`UnrestrictedAppDbContext.cs` is a second context *without* these filters, for rare admin/reporting screens that must see deleted rows.)

**Auto `UpdatedAt`.** `SaveChangesAsync` is overridden: any modified entity gets `UpdatedAt = now` stamped before saving. Nobody ever sets it by hand.

### 5.3 Migrations = `prisma migrate`

```bash
dotnet ef migrations add AddDepartment --project src/IBT.Data --startup-project src/IBT.API --output-dir Migrations
dotnet ef database update             --project src/IBT.Data --startup-project src/IBT.API
```

> ⚠️ The template's `Program.cs` currently uses `EnsureCreated()` (a "just make the DB match, no history" shortcut — like `prisma db push`). Fine for prototyping; for real projects switch to `db.Database.Migrate()` and use migrations, or you won't be able to evolve the schema safely.

---

## 6. `IBT.Infrastructure` — The Adapters

**Frontend analogy:** your `lib/` folder — the axios instance, the analytics wrapper, the Firebase config. Code that talks to the outside world, hidden behind the contracts from §4.4.

### 6.1 `Services/`

- **`TokenService.cs`** — all the JWT work for our case study's login: creates the 15-minute magic-link token emailed to Jane, the short-lived access token her browser sends on every request, and the 7-day refresh token (64 random bytes — unguessable).
- **`EmailService.cs`** — currently a **stub that just logs the email to the console** (that's how you "receive" the magic link in development — check the terminal!). To go to production, replace this one file's internals with SendGrid/SES. Zero handlers change, because they only know `IEmailService`.
- **`CurrentUserService.cs`** — reads the user id/email/roles out of the JWT that ASP.NET already verified, so handlers can ask "who's calling?" without knowing HTTP exists.

### 6.2 `DependancyInjection.cs` — the Provider tree

This is where contracts get bound to implementations — the backend's `<Providers>`:

```csharp
services.AddDbContext<AppDbContext>(o => o.UseSqlite(connectionString));  // swap DB here (1 line!)
services.AddScoped<IApplicationDbContext>(p => p.GetRequiredService<AppDbContext>());
services.AddScoped<ITokenService, TokenService>();     // "whoever asks for ITokenService gets TokenService"
services.AddScoped<IEmailService, EmailService>();
services.AddScoped<ICurrentUserService, CurrentUserService>();
```

React equivalent so it clicks:

```tsx
<DbProvider value={sqliteDb}>
  <TokenServiceProvider value={new TokenService()}>
    <EmailServiceProvider value={new ConsoleEmailService()}>
      <App />   {/* every handler anywhere can now "useContext" these */}
```

(`Scoped` means "one instance per HTTP request" — like state that lives exactly as long as one request.)

> `Interfaces/` in this project (`IGenericRepository`, `IUserRepository`) is **legacy leftovers** from an older pattern — delete these in new projects.

---

## 7. `IBT.API` — The Express Layer

**Frontend-adjacent analogy:** if you've ever peeked at an Express/Next.js API-routes server, this is that layer: URLs in, JSON out.

### 7.1 `Program.cs` — the `index.js` of the server

Runs once at startup. In order: registers all services from §4.1/§6.2, configures **JWT verification** (checks signature, expiry with zero grace period, issuer/audience), defines **authorization policies** (e.g. `"SysAdmin"` = the roles bitmask must include the SysAdmin flag), sets **CORS** to allow only the React dev origins, then builds the middleware pipeline:

```csharp
app.UseMiddleware<ExceptionHandlingMiddleware>();  // 1st = outermost try/catch
app.UseCors("AllowReactApp");                      // browser preflight answers
app.UseAuthentication();                           // verify JWT → attach user to request
app.UseAuthorization();                            // enforce [Authorize] / policies
app.MapControllers();                              // finally: route to controllers
```

Order matters exactly like Express `app.use(...)` order matters.

### 7.2 `Controllers/` — the routes (deliberately dumb)

`UserController.cs`, from our case study:

```csharp
[ApiController]
[Route("api/[controller]")]     // class UsersController → URL prefix /api/users
[Authorize]                     // every endpoint here requires a valid JWT
public class UsersController : ControllerBase
{
    private readonly ISender _sender;   // the "dispatch" function, injected

    [HttpPost]                          // POST /api/users  ← the admin creating Jane lands here
    public async Task<ActionResult<Result<UserDto>>> CreateUser(
        CreateUserCommand command, CancellationToken ct)
    //  ^ the JSON body is auto-parsed into the command — like typed req.body
    {
        var result = await _sender.Send(command, ct);   // dispatch → handler from §4.2 runs
        if (!result.Success) return BadRequest(result);
        return CreatedAtAction(nameof(GetUser), new { id = result.Data?.Id }, result);  // 201
    }
}
```

Express translation:

```ts
router.post('/api/users', authRequired, async (req, res) => {
  const result = await dispatch(new CreateUserCommand(req.body));
  res.status(result.success ? 201 : 400).json(result);
});
```

**The rule:** controllers contain zero logic. Parse → dispatch → return. If you're tempted to write an `if` about business rules in a controller, it belongs in a handler.

### 7.3 `Middleware/ExceptionHandlingMiddleware.cs` — the global error boundary

Wraps everything in one `try/catch` (think **React Error Boundary** for the whole server). Catches the typed exceptions from §4.6 and turns them into the consistent JSON error your frontend can rely on:

```json
{ "status": 400, "message": "Validation failed", "errors": { "Email": ["Email already in use."] } }
```

Unknown exceptions → `500` + generic message; the real stack trace goes to server logs only.

### 7.4 `appsettings.json` — the `.env` file

Connection string, JWT secret, token lifetimes. `appsettings.Development.json` overrides per environment, exactly like `.env.development`. **Never commit real production secrets** — use environment variables or `dotnet user-secrets`.

---

## 8. The Case Study, Replayed With Filenames

**Part A — Admin creates Jane** (`POST /api/users`)

1. React sends the JSON with the admin's `Authorization: Bearer <token>` header.
2. `ExceptionHandlingMiddleware` wraps the request; JWT middleware verifies the admin's token.
3. `UserController.CreateUser` parses the body into `CreateUserCommand` and dispatches it.
4. `ValidationBehavior` runs `CreateUserValidator` — email format, lengths, **and an async DB check that `jane@ibt.edu` isn't taken**. Duplicate? → `ValidationException` → middleware returns `400` with field errors. Handler never runs.
5. `CreateUserHandler` builds the `User` entity, parses `"Teacher"` into the roles bitmask, `_context.Users.Add(user)`, `SaveChangesAsync`.
6. `AppDbContext` writes the row to SQLite (Guid id + `CreatedAt` auto-set via `BaseEntity`).
7. Frontend receives `201` with `{ success: true, data: { id, email, fullName, ... } }`.

**Part B — Jane logs in (magic link — no password exists anywhere)**

1. Jane types her email → React calls `POST /api/auth/send-magic-link` → `SendMagicLink.cs` handler generates a 15-minute token via `ITokenService`, stores it on her row, and `IEmailService` "sends" it (in dev: printed to the API console). The response is identical whether the email exists or not — so attackers can't probe which emails are registered.
2. Jane clicks the link → React grabs the token from the URL → `POST /api/auth/verify` → `VerifyMagicLink.cs` checks it matches, isn't expired, wasn't used, then **clears it** (one-time use) and returns an access token (15 min) + refresh token (7 days).
3. React stores tokens; axios interceptor adds `Authorization: Bearer <accessToken>` to every call; when it expires, `POST /api/auth/refresh` swaps the refresh token for fresh ones (the old refresh token is invalidated — "rotation", so a stolen one dies fast).

**Part C — "Welcome, Jane"**

1. React calls `GET /api/auth/me`.
2. JWT middleware verifies her token; `AuthController` dispatches `GetCurrentUserQuery`.
3. `GetCurrentUserHandler` (§4.3) asks `ICurrentUserService` for her id (from the JWT), loads her row read-only, returns `CurrentUserDto`.
4. React renders `Welcome, {data.fullName}`.

---

## 9. `ibt-client` — The Part You Already Know

React 19 + TypeScript + Vite scaffold. What each library is *for*, relative to this backend:

- **axios** — one instance with `baseURL` + an interceptor that attaches the Bearer token and, on `401`, calls `/api/auth/refresh` and retries.
- **@tanstack/react-query** — all server state. Each backend endpoint gets a hook: `useQuery(['users', page, search])` ↔ `GET /api/users`, `useMutation` ↔ `CreateUserCommand`. Invalidate `['users']` after a create — the paginated list refetches.
- **zustand** — tiny client state (the auth session, UI toggles). Don't mirror server data here; that's react-query's job.
- **react-router-dom v7** — routing, including the `/verify?token=...` magic-link landing page.

Type your API responses to match §4.7's envelopes:

```ts
interface Result<T> { success: boolean; data: T | null; message: string | null;
                      errors: Record<string, string[]> | null; }
interface PaginatedList<T> { items: T[]; pageNumber: number; totalPages: number; totalCount: number; }
```

Suggested folder layout mirroring the backend's vertical slices: `src/api/`, `src/features/users/`, `src/features/auth/`, `src/components/`, `src/stores/`.

> ⚠️ Cleanup for new projects: `package.json` accidentally includes two unrelated packages named `query` and `tanstack`. Delete both — only `@tanstack/react-query` is real.

---

## 10. "Where Does My Code Go?" — Decision Table

| You need to… | File/folder | Frontend equivalent of the move |
|---|---|---|
| Add a new table (e.g. `Department`) | `Domain/Entities/Department.cs` | Add a type to `types/` |
| Add a use case (e.g. "assign head of department") | `Application/Features/Departments/Commands/AssignHead.cs` | Add an action + reducer |
| Add input rules | The validator class in that same file | Add a Zod schema |
| Change what JSON the API returns | `Features/<X>/DTOs/` | Change a response type |
| Call an external service (email/SMS/files) | Interface in `Application/Common/Interfaces/` + impl in `Infrastructure/Services/` + one line in `Infrastructure/DependancyInjection.cs` | Add a Context + Provider |
| Configure a column (unique, max length, relation) | `Data/AppDbContext.OnModelCreating` | Edit `schema.prisma` |
| Expose a new URL | `API/Controllers/` — thin, dispatch only | Add an Express route |
| Do something on *every* request | `Application/Common/Behaviors/` (per dispatch) or `API/Middleware/` (per HTTP request) | Redux middleware / axios interceptor |
| Add a config value | `API/appsettings.json` | `.env` |

---

## 11. Checklist — Starting a New Project From This Template

1. Copy the repo; delete `bin/`, `obj/`, `node_modules/`, `*.db`, any `Migrations/` (these are build artifacts, like `dist/`).
2. Rename `IBT` → `{YourProject}` everywhere: folders, `.csproj`, namespaces, `.sln`, `ibt-client` → `{yourproject}-client`.
3. In **Domain**, keep `BaseEntity` + `User`; replace school-specific entities/enums with your own.
4. In **Application**, keep `Common/` and the `Auth/` + `Users/` features; add your features as new vertical-slice folders.
5. Update `IApplicationDbContext` + `AppDbContext` (DbSets, column config, a `HasQueryFilter` per entity, seed data).
6. Pick the DB provider in `Infrastructure/DependancyInjection.cs` (`UseSqlite` → `UseNpgsql`/`UseSqlServer`); switch `Program.cs` from `EnsureCreated()` to `Migrate()`; create the first migration.
7. Generate a fresh JWT secret (≥ 32 random chars); keep it out of `appsettings.json`.
8. Wire a real email provider into `EmailService` — the login flow depends on it.
9. Delete legacy `Infrastructure/Interfaces/` files and the stray `query`/`tanstack` npm packages.
10. Update CORS origins + the frontend axios `baseURL`.
11. Keep the conventions: `Result<T>` from commands, `PaginatedList<T>` from list queries, one file per use case, validators beside their commands, soft delete everywhere.

---

## 12. Cheat-Sheet Recap

- **Clean Architecture** = "components use hooks, hooks use axios" scaled up: logic talks to contracts, outer layers plug in real implementations, dependencies only point inward.
- **CQRS + MediatR** = Redux for the backend: dispatch a Command/Query, exactly one Handler processes it, Behaviors are the middleware.
- **FluentValidation** = Zod that can also `await` database checks, auto-run before every handler.
- **EF Core** = Prisma: `DbSet<T>` ≈ models, `OnModelCreating` ≈ `schema.prisma`, migrations ≈ `prisma migrate`.
- **DI** = React Context: constructors declare what they need; `DependancyInjection.cs` files are the Provider tree.
- **Result pattern** = every write returns `{ success, data, message, errors }` — your frontend only ever handles one shape.
- **Soft delete + audit stamps** = free on every table via `BaseEntity` + one query filter + one `SaveChangesAsync` override.
- **Magic-link auth** = no passwords stored, one-time 15-min email links, short access tokens + rotating refresh tokens.
