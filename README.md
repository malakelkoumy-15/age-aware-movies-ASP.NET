# Age-Aware Movies

A website that recommends films people will like and that suit their age. It is the application of the bachelor thesis *Recommendation Engines for Age-Appropriate Content Curation*.

Viewers rate a few films with 👍 or 👎. A trained model scores all 2,810 films from those ratings, and an age rule decides which ones may be shown.

| Age | Films that may be shown | Number of films |
|---|---|---|
| Under 7 | G | 169 |
| 7–12 | up to PG | 650 |
| 13–17 | up to PG-13 | 1,119 |
| 18 and over | all | 2,810 |

TV ratings are treated in the same way. Under 18, films without an age rating are hidden.

These are the numbers of the thesis. If you build the film list yourself, they can differ by a few films, because the age ratings on Wikidata and TMDb change over time.

## Start the app

The commands are for PowerShell on Windows. Run them in the main folder of this project (the one with this README) unless the text says otherwise.

### Once per computer

You need the .NET 8 SDK, Python 3.12 and Node.js. The app was tested with Node.js 24.

First download the project. With Git:

```powershell
git clone https://github.com/malakelkoumy-15/age-aware-movies-ASP.NET.git
```

```powershell
cd age-aware-movies-ASP.NET
```

Without Git: on the GitHub page, press **Code → Download ZIP**, unpack it, and open PowerShell in the folder that contains this README.

1. Install the packages for the recommender:

   ```powershell
   python -m venv recommender\.venv
   ```

   ```powershell
   .\recommender\.venv\Scripts\python.exe -m pip install -r recommender\requirements.txt
   ```

2. Install the packages for the website:

   ```powershell
   npm.cmd ci --prefix src\ibt-client
   ```

   Type `npm.cmd`, not `npm`: with the default Windows settings, PowerShell blocks `npm`.

3. Create the key that signs logins:

   ```powershell
   node tools/create-login-key.mjs
   ```

4. Save a TMDb key. The next step needs it to look up age ratings, and the website uses it for posters. It is free: make an account at [themoviedb.org](https://www.themoviedb.org/), open **Settings → API** and request a key. TMDb then shows an **API Key** and a longer **API Read Access Token**. Either one works.

   ```powershell
   node tools/save-tmdb-key.mjs
   ```

   Paste the key when it asks, and press Enter. Only dots are shown. The script checks the key with TMDb before it saves it.

5. Build the trained model and the film list. They are not in this repository, because they are made from MovieLens data (see [The MovieLens data](#the-movielens-data)).

   ```powershell
   .\recommender\.venv\Scripts\python.exe recommender\build_data.py
   ```

   This downloads about 7 MB and looks up the age ratings on Wikidata and TMDb. It takes about 10 minutes, and it can be quiet for a minute at a time. If it stops halfway, run it again: it continues where it stopped. It should end with `Done`.

6. Create the database and import the films:

   ```powershell
   dotnet run --project src\IBT.API --launch-profile IBT.API -- --import ..\..\import-data
   ```

   This prints thousands of lines. Near the end, it should say `2810 in database`. The path starts with `..\..` because the API runs inside `src\IBT.API`.

Both keys are stored in your Windows user profile, not in the project, so they cannot end up in Git.

### Every time

The app has three parts. Start each one in its own terminal and leave it open. Press Ctrl+C to stop it.

1. The recommender:

   ```powershell
   .\recommender\.venv\Scripts\python.exe -m uvicorn service:app --app-dir recommender --host 127.0.0.1 --port 8001
   ```

2. The API:

   ```powershell
   dotnet run --project src\IBT.API --launch-profile IBT.API
   ```

3. The website:

   ```powershell
   npm.cmd run dev --prefix src\ibt-client
   ```

Then open http://localhost:3000 and create an account. There are no passwords: you log in with a link. No emails are sent, so **the link appears in the API's terminal**. It works once, for 15 minutes.

### If something goes wrong

| Message | What to do |
|---|---|
| `running scripts is disabled on this system` | Type `npm.cmd` instead of `npm`. |
| `Jwt:Secret is missing` | Create the login key (step 3 above). |
| `The recommender is not running` | Start the recommender. |
| `No TMDb key found` | Save a TMDb key (step 4 above). |
| `No such file or directory: ... model.pkl.gz`, or `Import file not found` | Build the model and the film list (step 5 above). |
| The website finds no films | Import the films (step 6 above). |
| Port 3000, 5001 or 8001 is already in use | The program is probably still running in another terminal. |
| `warning NU1603` | Harmless, you can ignore it. .NET uses a slightly newer version of two packages, and the app works with it. |
| `The ASP.NET Core developer certificate is not trusted` | Harmless, you can ignore it. The website does not use this certificate. |

## How it is built

```mermaid
graph LR
    WEB["Website<br/>React, port 3000"] --> API["API<br/>ASP.NET Core, port 5001"]
    API --> DB[("SQLite<br/>ibt.db")]
    API --> REC["Recommender<br/>Python, port 8001"]
    API --> TMDB["TMDb<br/>posters"]
```

- **The website** only talks to the API.
- **The API** handles logins, ratings and the database, and applies the age rule to search and ratings.
- **The recommender** calculates the lists. It stores nothing: the API sends it the viewer's age and ratings each time. It only accepts requests from the same computer.

### What happens when a viewer opens "For you"

1. The website asks the API for `/api/recommendations` and sends the login token.
2. The API reads the viewer's age and ratings from the database.
3. The recommender gives every film a score: half from people with similar taste (RP3β, trained on MovieLens-1M) and half from the film's content (genres, title words and decade).
4. The age rule skips every film that is not allowed. The first 10 that remain are the list.
5. The API adds titles and posters, and the website shows them.

### Why C# and Python?

`recommender/core.py` is the unchanged code of the thesis. Keeping it in Python means the app gives the same results as the thesis code. Everything around it is written in C#.

### Folders

| Folder | What is in it |
|---|---|
| `src/IBT.API` | Controllers (the web addresses), settings and startup |
| `src/IBT.Application` | What the app can do, one file per action, in `Features` |
| `src/IBT.Domain` | The tables as C# classes: `User`, `Movie`, `Rating`, `ShownPoster` |
| `src/IBT.Data` | The database connection and the film import |
| `src/IBT.Infrastructure` | Connections to the recommender and TMDb, and the login tokens |
| `src/ibt-client` | The website |
| `recommender` | The thesis code, the Python service and `build_data.py`, which builds the trained model |
| `import-data` | The film catalogue that is imported (made by `build_data.py`) |
| `tools` | Scripts that save the two keys |
| `notebooks` | The four notebooks of the thesis |

The API uses **MediatR**: a controller passes each request to one handler, for example `GetRecommendations.cs`. **FluentValidation** checks the input first.

The project started from the IBT template. Some of its files, such as `Course.cs` and `PurchaseRequest.cs`, are still there but are not used by this app. `PROJECT_TEMPLATE.md` and `ARCHITECTURE_DIAGRAMS.md` describe the template, not this app.

### Main API addresses

While the API is running, all addresses are listed at http://localhost:5001/swagger.

| Address | What it does |
|---|---|
| `POST /api/auth/register`, `send-magic-link`, `verify` | Create an account and log in |
| `GET`, `PATCH`, `DELETE /api/me` | Show, change or delete your own account |
| `GET /api/grid` | Posters to rate; varied films for children under 13 |
| `GET /api/movies/search`, `/api/movies/{id}` | Search films, and open one film |
| `PUT`, `DELETE /api/ratings/{id}` | Like, dislike or remove a rating |
| `GET /api/recommendations` | The 10 films with reasons and scores |
| `GET /api/compare` | What changes if you like or dislike a film |
| `GET /api/tests` | The 17 test cases |

## The notebooks

The `notebooks` folder has the experiments of the thesis. They are not needed to run the app. They were made for Google Colab, and their results are saved inside them, so you can read them on GitHub without running anything.

| Notebook | What it does | What it needs |
|---|---|---|
| `1_Reproduction.ipynb` | Repeats the MovieLens-1M part of a published study (Ungruh et al., RecSys '25) on how well recommenders serve children | Google Drive, to save its results for notebooks 2 and 4 |
| `2_Age_Filter.ipynb` | Finds an age rating for each film and measures what happens when unsuitable films are filtered out | The results of notebook 1, and your own free TMDb key |
| `3_Recommender_Scenarios.ipynb` | Shows the app's recommender step by step, with the 17 test cases and the scenarios of the thesis | `core.py` and `item_ratings.csv` from the `recommender` folder (`build_data.py` makes the second one) |
| `4_Tiers_and_Gender.ipynb` | Measures the accuracy cost of each age tier, and compares girls and boys | The results of notebooks 1 and 2 |

Run 1, 2 and 4 in that order. Notebook 3 can be run by itself. Its last, optional section starts an older version of the app that is not in this repository.

Never save a notebook with your TMDb key still in it.

## The MovieLens data

The original MovieLens files are not in this repository, because their licence does not allow sharing them without permission.

- Download page: https://grouplens.org/datasets/movielens/1m/
- Direct download: https://files.grouplens.org/datasets/movielens/ml-1m.zip

You do not have to download anything by hand: `build_data.py` and the notebooks do it themselves. They also use [MovieLens-20M](https://grouplens.org/datasets/movielens/20m/), for the IMDb and TMDb numbers of the films. By running them, you agree to the MovieLens licence.

The app needs three files that are made from this data. `build_data.py` makes them on your computer:

| File | What it is |
|---|---|
| `recommender/model.pkl.gz` | The trained model |
| `recommender/item_ratings.csv` | The film list with IMDb and TMDb numbers, and age ratings from Wikidata and TMDb |
| `import-data/movies.json` | The film catalogue that is imported into the database |

They are listed in `.gitignore`, together with the downloads in `movielens-data`. Do not add them to Git.

Wikidata and TMDb change over time, so a few age ratings can differ from those in the thesis.

## Testing

Log in, open **How it works** and press **Run the 17 test cases**. It should say **17 of 17 passed**.

The app was also compared with its first version, written completely in Python. Both gave the same recommendations for the same viewers and ratings.

## Limitations

- A child can open Settings and change their own age, which changes the age rule.
- Login links are shown in the API's terminal. A public website would need real emails.
- The films come from MovieLens-1M, which ends in 2000, so newer films are missing.
- 11 films have no TMDb or IMDb number, so they never get a poster.

## Sources

- Ratings and films: [MovieLens-1M](https://grouplens.org/datasets/movielens/1m/) by GroupLens. Read its terms before using the data: they allow research, but not commercial use or sharing the data without permission.
- Citation: F. Maxwell Harper and Joseph A. Konstan. 2015. The MovieLens Datasets: History and Context. ACM Transactions on Interactive Intelligent Systems 5, 4, Article 19. https://doi.org/10.1145/2827872
- Age ratings: [Wikidata](https://www.wikidata.org/) and TMDb
- Posters and descriptions: [TMDb](https://www.themoviedb.org/). This product uses the TMDB API but is not endorsed or certified by TMDB.
