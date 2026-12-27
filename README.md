# SharpMind

[![Verify](https://github.com/Andrew543210/dotnet-react-sharpmind-learningplatform/actions/workflows/ci.yml/badge.svg)](https://github.com/Andrew543210/dotnet-react-sharpmind-learningplatform/actions/workflows/ci.yml)
[![Quality gate](https://sonarcloud.io/api/project_badges/measure?project=Andrew543210_dotnet-react-sharpmind-learningplatform&metric=alert_status)](https://sonarcloud.io/summary/new_code?id=Andrew543210_dotnet-react-sharpmind-learningplatform)
[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=Andrew543210_dotnet-react-sharpmind-learningplatform&metric=coverage)](https://sonarcloud.io/summary/new_code?id=Andrew543210_dotnet-react-sharpmind-learningplatform)

SharpMind is a learning platform for IT courses with practice and mentor support. A student reads the lessons, takes the tests, gets feedback on their own solutions and confirms the finished programme with a certificate.

The interface and the ten bundled courses are in Ukrainian; the code and the documentation are in English.

The path through a course is: catalog → request → mentor's approval → lessons, tests and practice → final exam → certificate. The server keeps every attempt, applies the progress rules and checks access to the materials; courses are archived and accounts blocked rather than deleted, so study records stay intact.

![The course catalog](docs/screenshots/catalog.png)

## Features

**For students**

- A public catalog with search, topic and level filters, sorting and pagination.
- Registration, sign-in and sign-out, password change.
- A course request that a mentor answers with a reason; a rejected student can ask again.
- Lessons with worked examples, self-checks, links to official documentation and videos.
- Tests of ten questions with an explained review right after a passed attempt, a history of attempts, a pause between retries and the best score kept.
- Practical work with a draft kept in the current tab, graded by a mentor against a rubric, and resubmission after revision.
- Progress, a pseudonymous course ranking, and a certificate with its own number that anyone with the link can verify, print or save as PDF.

**For mentors and administrators**

- A studio for course drafts: lessons, questions, module order, publishing and archiving.
- Course requests, the grading queue and course statistics.
- PNG/JPEG/WebP images up to 5 MiB and MP4/WebM videos up to 100 MiB, visible only to the course's mentor, administrators and enrolled students. Every video needs a text version and may carry WebVTT captions.
- Role management, account blocking, mentor reassignment and support replies.

![A lesson with the course outline](docs/screenshots/lesson-desktop.png)

All courses are free: the platform collects no card data and simulates no payments. A certificate confirms that a SharpMind programme was completed; it is not a state accreditation.

## Technology and architecture

- React 19 with strict TypeScript, Vite and React Router; Manrope and JetBrains Mono are served locally.
- ASP.NET Core 10 Minimal API with typed results, built-in validation, OpenAPI, Identity, cookie sessions, antiforgery tokens and rate limiting.
- EF Core 10 with migrations and PostgreSQL 18.
- xUnit with WebApplicationFactory against a real PostgreSQL, Vitest with Testing Library, Playwright with axe.

SharpMind is a modular monolith. `Domain` holds the entities, the shape of a programme and the learning rules; `Features` holds one group of endpoints per area with their HTTP contracts and scenarios, joined in `Endpoints.cs`; `Infrastructure` holds EF Core, migrations, Identity and the setup commands.

```text
src/SharpMind.Api/
  Domain/          entities, the programme and its rules
  Features/        endpoints by area, contracts and application scenarios
  Infrastructure/  EF Core, migrations, Identity, setup commands
  Content/         ten course programmes
web/src/
  app/             routes and the page shell
  features/        auth, catalog, learning, staff, support
  shared/          API client, types and common components
tests/             domain rules and API tests
scripts/           start, build, tests and backups
```

PostgreSQL was chosen for its transactions, unique constraints and row locks under parallel requests. Users, enrollments, attempts, submissions, certificates and media records are relational. A course programme is one validated `jsonb` document that cannot change once students are enrolled, and progress refers to its stable module keys; this lets the editor save a draft as a whole.

A handler states every answer it can give in its return type, and the validation attributes of the contracts are checked before it runs. A broken rule is thrown as a `RuleException` and answered in one place, `FailureHandler`, as problem details in Ukrainian. In development the API describes itself at [localhost:5080/openapi/v1.json](http://localhost:5080/openapi/v1.json).

The catalog, a course and the about page are open to search engines. The server writes their title, description and preview picture into the page, because search engines and messengers read it without running the client; a course also carries [schema.org](https://schema.org/Course) data, and `/sitemap.xml` lists the published courses. A certificate, which anyone with the link can open, and everything behind the sign-in ask not to be indexed.

On the client, `shared/api.ts` isolates the network contract, and `hooks.ts` covers loading, resubmission and the protection of unsaved forms. Every page is a separate chunk.

More detail: [product decisions](docs/product.md), [security model](docs/security.md), [course sources](docs/content-sources.md).

## Demo data or an empty system

**Demo** adds ten complete short courses with 20 modules, 20 practical assignments and 300 questions. Each course has two module tests and a final exam of ten questions each, and takes about 6–8 hours with practice.

**Empty** creates only the database schema: no users, courses, requests or results. The first administrator comes from a separate command, and courses are created in the studio.

Setup never deletes data. A repeated import adds only the missing courses and accounts and does not overwrite materials, passwords or results; `--empty` does not clear a filled database. A truly clean start needs a new database or a new Compose project.

## Run everything in Docker

You need Git, Docker with Docker Compose (Linux containers) and Node.js 24 LTS for the configuration script. The .NET SDK is not needed: the build runs in a container.

```powershell
git clone https://github.com/Andrew543210/dotnet-react-sharpmind-learningplatform.git
cd dotnet-react-sharpmind-learningplatform
node scripts/configure.mjs
docker compose --profile app build app
```

`configure.mjs` creates a `.env` file, ignored by Git, with random local passwords and storage paths; an existing `.env` is left as it is. Without Node.js, copy `.env.example` to `.env` and replace `POSTGRES_PASSWORD` and `Demo__Password` with long random values of your own.

Then choose **one** way to fill the database. Setup commands run in a separate one-off service, `setup`: only it receives `Demo__Password` and `Bootstrap__*`, and the long-running `app` container never holds them.

### Option A: with demo data

```powershell
docker compose --profile setup run --rm setup --migrate --seed-demo --seed-content
docker compose --profile app up -d --wait
```

Open [http://localhost:8080](http://localhost:8080). Readiness is reported at [http://localhost:8080/api/health/ready](http://localhost:8080/api/health/ready).

| Role | Email | Area |
| --- | --- | --- |
| Administrator | `admin@demo.sharpmind.test` | All administration |
| Mentor | `mentor@demo.sharpmind.test` | C#, Java, C++, Go |
| Mentor | `mentor2@demo.sharpmind.test` | React, Angular, Frontend, JavaScript |
| Mentor | `mentor3@demo.sharpmind.test` | Python / Data Science |
| Mentor | `mentor4@demo.sharpmind.test` | DevOps |
| Student | `student@demo.sharpmind.test` | Studying |

All demo accounts share the **local** password from `Demo__Password` in your `.env`. It is generated during configuration and never published. The `.test` addresses are not real, and the application sends no email. Demo setup is refused in Production.

The demo contains no invented results: the student requests a course, and the mentor opens access and grades the work. To try it, use two separate browser sessions, one for the student and one for the mentor of that area.

### Option B: an empty system

```powershell
docker compose --profile setup run --rm setup --migrate
docker compose --profile app up -d --wait
```

The catalog is empty and there are no accounts. For the first administrator, add to the local `.env`:

```dotenv
Bootstrap__Email=owner@example.com
Bootstrap__FullName=Platform administrator
Bootstrap__Password=replace-with-a-unique-passphrase-of-at-least-15-characters
```

Replace the example password with your own and run:

```powershell
docker compose --profile setup run --rm setup --bootstrap-admin
```

The command refuses to create a second first administrator or an account whose email is already registered, and it never changes existing accounts. An unknown option, such as a typo in `--seed-demo`, stops it before anything changes in the database. Remove `Bootstrap__Password` from `.env` once it succeeds, then sign in as the administrator. Everyone else registers as a student; the administrator appoints mentors on the users page.

To import only the courses, without demo accounts, first create a real mentor, set their email as `Content__MentorEmail` in `.env`, and run:

```powershell
docker compose --profile setup run --rm setup --seed-content
```

### Status, stop and restart

```powershell
docker compose --profile app ps
docker compose --profile app logs --tail 100 app
docker compose --profile app stop
docker compose --profile app up -d --wait
```

The database, media and session keys live in the named volumes `postgres-data`, `media-data` and `keys-data`, and a stop keeps them. **`docker compose down -v` deletes the volumes with their data**, so do not use it for an ordinary stop.

Ports are bound to `127.0.0.1`: `54329` for PostgreSQL and `8080` for the application. If one is taken, change `POSTGRES_PORT` or `APP_PORT` in `.env`; an API that runs outside Docker also reads the port in `ConnectionStrings__Database`. Changing the password in `.env` does not change it in an existing database; use PostgreSQL's own procedure for that.

For a second, independent installation use another env file, other ports and another project name: `docker compose -p sharpmind-empty --env-file .env.empty --profile app ...`. It gets its own volumes.

## Run for development

PostgreSQL runs in Docker, React and .NET run locally. You need the .NET 10 SDK (**10.0.400 or newer in the 10.0 line**, set in `global.json`), Node.js 24 LTS with npm, and Docker.

From the root of a clean clone, run one command:

```powershell
# Demo: database, migrations, ten courses and demo accounts
node scripts/setup.mjs --demo

# OR an empty database: no accounts, no courses
node scripts/setup.mjs --empty
```

The script creates `.env`, starts PostgreSQL, restores the EF tool and the locked dependencies, applies the migrations and runs the chosen setup. Both commands keep existing data.

Then, in two terminals:

```powershell
# Terminal 1: API
node scripts/run.mjs api
```

```powershell
# Terminal 2: client
node scripts/run.mjs web
```

Open the client at [http://127.0.0.1:5173](http://127.0.0.1:5173); Vite passes `/api` on to the API at [http://localhost:5080/api/health/ready](http://localhost:5080/api/health/ready). Media and keys are stored under `Media__RootPath` and `DataProtection__KeyPath` from `.env`, by default `data/media` and `data/keys`. For the first administrator of an empty system, set `Bootstrap__*` in `.env` and run `node scripts/run.mjs db-task --bootstrap-admin`. A local API and the container keep files in different places, so move the media and keys together with the database when you switch.

## Learning rules

1. Every lesson is marked as read.
2. Every module test is passed with at least **70%**.
3. A mentor grades every practical work with at least **60/100**: correctness 40, reasoning 25, testing 25, clarity 10.
4. This opens the final exam, which needs **80%**.
5. Asking for the certificate again returns the same one. The name, course title and score are fixed when it is issued.

There are 60 seconds between test attempts, and up to 10 attempts at a module test and 5 at the final exam in 24 hours. After a failed attempt the student sees only the number of correct answers; the review with correct options and explanations opens after a passed one, so a test cannot be passed by copying the previous review. Practical work cannot be overwritten while it waits for grading; after a grade below 60 a new version is allowed, with its own history. The programme and media of a course are locked after the first approved enrollment, so a changed programme needs a new course. Archiving closes a course to new students and rejects the waiting requests with a stated reason.

| A lesson on a phone | A certificate |
| --- | --- |
| ![A lesson on a phone](docs/screenshots/lesson-mobile.png) | ![A certificate anyone can verify](docs/screenshots/certificate.png) |

## Configuration and migrations

[.env.example](.env.example) lists the settings without working secrets. Git ignores `.env`, `data`, databases, media, keys, `node_modules`, `bin/obj` and test results.

Migrations are applied by a separate command, not on every start of the server:

```powershell
node scripts/run.mjs db-task --migrate
```

After a model change, create the next migration, review it and commit it together with the snapshot. For the EF tools, pass `ConnectionStrings__Database` through the environment and keep the secret out of command arguments and Git.

## Checks

After the local setup, with PostgreSQL running:

```powershell
dotnet restore --locked-mode
dotnet build --no-restore -c Release
dotnet format --verify-no-changes --no-restore
node scripts/test-backend.mjs -c Release
npm ci --prefix web
npm run typecheck --prefix web
npm run lint --prefix web -- --deny-warnings
npm run format:check --prefix web
npm run test:coverage --prefix web
npm run build --prefix web
node scripts/audit-dependencies.mjs
```

The API tests create random `sharpmind_test_*` databases and drop only those. To use another PostgreSQL, set `SHARPMIND_TEST_CONNECTION` to an account that may create databases. CI requires at least 80% line and branch coverage of the API and the client; for the API:

```powershell
node scripts/test-backend.mjs -c Release --settings tests/SharpMind.Api.Tests/coverage.runsettings --collect "XPlat Code Coverage" --results-directory backend-results
node scripts/check-coverage.mjs backend-results 80
```

The image check starts a built image next to a temporary database, applies the migrations, waits for the health check under a public host name and removes only the containers and network it created:

```powershell
docker build -t sharpmind:ci .
node scripts/smoke-image.mjs sharpmind:ci
```

End-to-end tests:

```powershell
npm exec --prefix web playwright install chromium
node scripts/e2e.mjs
```

They build the client and open it the way it is released: served by the API, on port 5081. The run has its own `sharpmind_e2e_*` database with demo data and its own temporary folder for media and keys, and removes both afterwards. They use the same local PostgreSQL, or the one given in `PGHOST`, `PGPORT`, `PGUSER` and `PGPASSWORD`. The tests cover requests, mentor decisions, studying, grading, certificates, images and videos, access, filters, small screens, the browser policy and the accessibility (axe) of every page for each role. The video fixture is a short technical clip, not course material. Screenshots go to `web/test-results/screenshots`; to refresh the ones in this file, run `$env:SCREENSHOT_DIR='../docs/screenshots'; node scripts/e2e.mjs` (the path is relative to `web`).

NuGet audit:

```powershell
dotnet list package --vulnerable --include-transitive --format json > dependency-audit.json
node scripts/check-dotnet-audit.mjs dependency-audit.json
```

[GitHub Actions](https://github.com/Andrew543210/dotnet-react-sharpmind-learningplatform/actions/workflows/ci.yml) runs all of these checks on every push and once a week, so a new advisory is noticed even when nothing changes. A second workflow sends the code and both coverage reports to [SonarQube Cloud](https://sonarcloud.io/summary/new_code?id=Andrew543210_dotnet-react-sharpmind-learningplatform) and fails when the quality gate does; `SonarQube.Analysis.xml` holds its settings, with the reason next to every rule that is switched off.

## Build and deployment

```powershell
node scripts/publish.mjs
```

The result is `data/publish` with the API and the production build of React in `wwwroot`. The Dockerfile does the same in stages and runs the process as an unprivileged user.

The Compose file is meant for local use: it runs in Development with loopback ports. For production:

- Use the Production environment, a real PostgreSQL with minimal rights and an encrypted connection, a proper secret store and your own domain.
- Set up HTTPS in Kestrel or behind a TLS proxy. Name the exact trusted proxy address in `ReverseProxy__Address`; other forwarded headers are ignored.
- Set `AllowedHosts` to the public host names, separated by semicolons. The health check of the image uses the first of them.
- The server sends HSTS for one year, so be sure that the domain stays on HTTPS before opening it to people.
- Keep `DataProtection__KeyPath` and `Media__RootPath` on protected storage. Outside Development and Testing both are required and the server refuses to start without them. A persistent disk is enough for one instance; several replicas need shared storage and shared limits.
- Apply migrations as a separate step after a backup, create the first administrator, and do not add demo accounts.
- Check readiness, sign-in, enrollment, media and a restore. Keep the operating system and base images updated.

## Backups

For the local Compose project:

```powershell
node scripts/backup.mjs
node scripts/restore-check.mjs data/backups/<timestamp>/database.dump
```

A backup holds a PostgreSQL custom archive, the media and the session keys. The files come from the application container when it is running, and otherwise from the folders of the local API; the script says so when a folder is missing. The check restores the archive into a separate `sharpmind_restore_*` database, reads the tables and drops only that database; it never touches working data. For a full production check, also start the application on the restored database with a copy of the media and go through the main scenarios.

Backups contain private data: restrict access, keep an encrypted copy off this machine and decide how long to keep them. Pause editing while the database and media are being copied so that both match. Before restoring on a working server, stop writes, check that the code version fits, and never replace the only working database with an unchecked archive.

## Limits of this version

- No payments, two-factor sign-in, email confirmation, password recovery or outgoing email. A known password can be changed on the account page.
- Submitted code is not executed, and there is no video transcoding or CDN; the browser must support the codec of an uploaded MP4 or WebM.
- Media is checked by signature and size, which is not an antivirus scan. Only mentors and administrators can upload.
- Blocking an account and archiving a course keep the study records. There is no automatic erasure of personal data.
- Request limits work within one process. Scaling out needs shared keys, storage and throttling.
- Videos and documentation open on external sites and may change; the sources and usage rights are listed in [content-sources.md](docs/content-sources.md).

## License

SharpMind is available under the [MIT License](LICENSE). Font licenses are kept in [docs/licenses](docs/licenses), and the notices of the client libraries in [third-party-notices.txt](web/public/third-party-notices.txt).
