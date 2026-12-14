# 3rd Semester Exam, Computer Science AP
### Real World Client: Business Esbjerg

## Project Description:
The purpose of this project is to develop a centralized holiday and absence management system that streamlines processes and provides a reliable overview of employee holiday resources. 
For Business Esbjerg to use instead of their current system, which consists of spreadsheets and email correspondence.

Our solution is designed with an emphasis on data integrity and maintainability, ensuring that changes to holiday rules and employee working conditions do not affect historical calculations or previously recorded activities.

But also with the possibility of legislation changes in the future. 
This means that every variable that makes up any holiday ruleset (A holiday ruleset being the set of holiday rules that make up the legislation) can be changed by the admin user.

## Current State of the Project
Login and logout with a JWT in an HttpOnly cookie.
Admin: create users, change roles, deactivate/reactivate users, register an employee's leave, create and activate holiday rule sets, manage closed days and see the activity log.
Employee: see own holiday balance, preview and request holiday, see own requests, cancel/withdraw a request and request a transfer of unused holiday.
Accountant: approve/deny holiday requests, cancellations and transfer requests, see expired and soon-to-expire holiday and change work hours.
Monthly holiday accrual runs automatically as a background job (MonthlyHolidayScheduler).

## Links for deployments
* Link for the deployed client side of this exam project: https://frontend-3rd-sem-exam.fly.dev/
* Link for the deployed server side of this exam project: https://backend-3rd-sem-exam.fly.dev/swagger


## Project Management
You can click 'Projects' on this repo to see our project board which we used throughout this project.

For managing this exam project we have used GitHub Projects to organize, plan, and track the development of the project. 

Our workflow provides a structured approach to project management, making sure that development progresses in an organized way and ensures that the team maintains an overview of both individual tasks and the overall completion of the team's user stories.
By using GitHub Projects alongside GitHub Issues and pull requests, we can connect requirements, development tasks, and code changes, making it easier to follow the development process and maintain transparency across the team.

The project board is organized into seven columns, representing the workflow from initial task creation to complete task implementation:

1. `User Story`: User stories describing the functionality and requirements of the system are initially created here. 
2. `Task Backlog`: Individual development tasks broken down from and linked to the user stories.
3. `Ready`: Tasks that have been prioritized and are ready to be picked up for development. 
4. `In Progress`: Tasks that are currently being worked on. 
5. `In Review`: Completed development tasks awaiting review before being considered finished. 
6. `Done, Tasks`: Tasks that have successfully passed review and has been merged to the main branch. 
7. `Done, User Story`: User stories that have been fully implemented, and merged, with all associated tasks completed.

The progression is shown with the board's Insights chart . The purple line shows completed issues throughout the entirety of the project.

<img width="1579" height="673" alt="Skærmbillede 2026-12-11 kl  10 18 44" src="https://github.com/user-attachments/assets/78c52e6a-41c5-487b-b4a8-27719075b7d2" />


## Project Architecture

### Backend Architecture
The backend follows a layered architecture divided into three main layers: API, Service, and Infrastructure (Infra). 
Each layer has a distinct responsibility, helping separate concerns and keep the codebase maintainable and testable.

#### Layers and Responsibilities 
1. API Layer 

The API layer is the entry point to the application. It handles incoming HTTP requests and communicates with the Service layer. 
Responsibilities: 
Exposes REST endpoints through controllers. Handles HTTP-specific concerns such as routing, authentication and authorization. 
Configures dependency injection and application services in Program.cs. Handles exceptions globally and returns appropriate HTTP responses. 
The API layer should contain as little business logic as possible. Its primary responsibility is to handle communication between the client and the application. 


2. Service Layer 

The Service layer contains the application's business logic and rules. It processes requests received from the API layer and coordinates the operations required to fulfil them. 
Responsibilities: 
Implements business logic and validation. Handles authentication and user-related operations. Manages password hashing and JWT token generation. 
Converts database entities into DTOs before returning data to the API layer. 
Defines service contracts and other interfaces. For example, AuthService handles registration, login and retrieving users without needing to know how HTTP requests or database connections work. 


3. Infrastructure Layer (Infra) 

The Infrastructure layer handles communication with external resources, primarily the database. 
Responsibilities: 
Defines database entities and their mappings. Manages database connections through LinqToDB. Implements database operations such as creating, retrieving and inserting (CRUD) users. 
Handles database initialization and role seeding. For example, LoginDb implements the database operations required by the authentication functionality.

#### Loose Coupling through Interfaces
To reduce coupling between components and layers, the backend uses interfaces to define contracts between different parts of the application. 
Instead of depending directly on concrete implementations, services depend on interfaces describing the functionality they require. 

For example, AuthService depends on ILoginDb rather than directly depending on LoginDb.
The ILoginDb interface defines the database operations available to the Service layer, while LoginDb provides the actual implementation using LinqToDB. 
This separation means that the business logic does not need to know how the database operations are implemented.

#### Benefits of using interfaces:
* Reduces coupling between components. 
* Makes implementations easier to replace without changing the consuming service. 
* Improves testability by allowing dependencies to be mocked or substituted. 
* Makes responsibilities and dependencies more explicit.

#### Dependency Injection
The backend uses ASP.NET Core's built-in dependency injection container. 
All registrations are collected in one place, `server/API/Program.cs`, and every class receives its dependencies through its constructor.

The lifetimes are chosen by what each class holds:

| Lifetime    | Registered types                                                                                          | Why                                                                                   |
|-------------|-----------------------------------------------------------------------------------------------------------|---------------------------------------------------------------------------------------|
| `Scoped`    | `LoginDb`, `HolidayDb`, the services (e.g. `HolidayService`, `AuthService`, `ClosedDayService`), the seeders | A new instance per HTTP request, so each request gets its own database connection. |
| `Singleton` | `IPasswordHasher`, `ITokenService`, `JwtSettings`, `TimeProvider`                                         | Stateless or read-only after startup, so one shared instance is enough.               |


### Frontend Architecture

#### Folder structure (`client/src`)
| Folder         | Responsibility                                                                                                |
|----------------|---------------------------------------------------------------------------------------------------------------|
| `pages/`       | One component per screen/route, for example `MyBalancePage`, `RequestHolidayPage` and `RuleSetsPage`.         |
| `components/`  | Reusable components such as `Header` and `RuleWarnings`. `components/ui/` holds the shadcn/ui components.     |
| `api/`         | `Api.ts` (generated, not made by hand), `client.ts` (configures the client) and `errors.ts` (error messages). |
| `auth/`        | `AuthContext` (who is logged in) and `RequireRole` (route guard).                                             |
| `holiday/`     | Pure helper functions for balances, rule sets and warnings, with no React code so they are easy to test.      |
| `activity/`, `admin/` | Helper logic for the activity log and user administration pages.                                              |
| `styles/`      | Global styles and theme.                                                                                      |
| `tests/`       | Frontend tests.                                                                                               

#### Communication with the backend
All HTTP calls go through the generated `Api.ts` class, which is created in `api/client.ts`, so the browser sends the jwt cookie automatically.
Because the client is generated from the backend's Swagger document (`bun run generate-api`), the TypeScript types for requests and responses always match the backend's DTOs.
When a DTO changes on the server, the `Api.ts` class can be regenerated.

#### State management and error handling
Global state is limited to the logged-in user (`AuthContext`). Everything else is local state in the page that uses it (`useState` and `useEffect`), with data fetched from the API.
Error responses from the backend (ProblemDetails) are translated into Danish user messages in `api/errors.ts`, so the user never sees raw technical errors.

#### Separation of logic and UI
Calculations that are not about rendering, such as which holiday hours can be used today, warnings and rule set field definitions,
are placed in plain TypeScript files in `holiday/`. This keeps the page components small and makes the logic testable without rendering anything.


## Branching strategies
The project uses feature branching. This makes sure that the `main` branch always holds the latest working version of the system, and no one develops directly on it.
Every new feature, bug fix or change is developed on its own branch, which is created from `main`.

Also at least one other developer must review and approve the PR. The author of a PR cannot approve their own PR.
Then, once the PR is approved, it can be merged into the `main` branch and the feature branch can be deleted.

The CI pipeline also runs automatically on the PR (see 'Continuous Integration' further down), so the tests are run before the change is merged.

### Branch Protection
This repo's `main` branch is protected with a rule set that enforces three rules on the `main` branch - with no bypass exception, not even the repo's owner.

1. No one can push or force push directly to the `main` branch
2. No one can delete the `main` branch
3. A merge to the `main` branch requires a pull request - furthermore, this PR requires at least one other contributor to approve this PR before it can be merged - and this contributor cannot be the same as the one who made the PR.


## Security: Auth

### How login works

1. The client sends `POST /Login` with username and password.
2. The server verifies the password (hashed) and creates a signed JWT token containing the user id, username and role. - Which expires after 2 hours.
3. The server sends the JWT back in a `Set-Cookie` header named `jwt`. The response body only contains the user info, **never the token**.
4. The browser automatically sends the cookie with every later request. The server reads and validates it (`JwtBearer` in `Program.cs`).
5. `POST /Logout` makes the server delete the cookie. This must be done server-side, since JavaScript cannot touch an HttpOnly cookie.
6. On page load the client calls `GET /GetMe` to find out whether the user is logged in.

### HttpOnly, Secure, and SameSite

| Measure         | Benefit                                                                              |
|-----------------|--------------------------------------------------------------------------------------|
| `HttpOnly`      | Prevents JavaScript from accessing the cookie, reducing the risk of token theft through Cross-Site Scripting (XSS) attacks. |
| `Secure`        | Ensures the cookie is only transmitted over HTTPS, protecting it from being exposed over unencrypted connections. |
| `SameSite=Strict` | The browser only sends the cookie on same-site requests. This works because the frontend server proxies `/api` to the backend, so the browser only talks to one origin. |


### Additional measures

- **Passwords** are hashed, never stored in plain text.
- **Role-based authorization** is enforced on the server with `[Authorize(Roles = "...")]`. The client-side route guards are only for user experience.


- **No CORS is needed.** The browser only calls its own origin (`/api`), which the frontend server forwards to the backend.

## Security: Authorization
-  Every controller or endpoint has 'Authorize'. The only anonymous endpoints are Login and Logout.
Role-based access control. 
Ownership checks in the Service layer. The services decide which records a user can touch. The user ID is always read from the token, never from the request, so an employee cannot act on someone else's data by changing an id.

- The admin manages users and rules but does not approve holiday. The accountant approves holidays but cannot create users or change rules. Employees can only act on their own data.
The server is the only real gatekeeper. RequireRole in the client only hides pages the user cannot use.
Accountability. Every state-changing action is written to the activity log with who did it and when.

| Role                            | Who                         | Purpose                                                   |
|---------------------------------|-----------------------------|-----------------------------------------------------------|
| **User (Medarbejder)**          | Employees                   | Use and request their own holiday                         |
| **Accountant (Ferieansvarlig)** | The person handling holiday | Approve/deny requests, follow balances, manage work hours |
| **Admin (Administrator)**       | System owner                | Users, roles, rule sets, closed days, activity log        |

### Access overview

| Action                                              | User (Medarbejder) | Accountant (Ferieansvarlig) | Admin (Administrator) |
|-----------------------------------------------------|:------------------:|:---------------------------:|:---------------------:|
| Log in and log out (no authentication required)     | Yes | Yes | Yes |
| Get own user info                                   | Yes | Yes | Yes |
| View closed days and holiday rule sets              | Yes | Yes | Yes |
| View own balance and requests                       | Yes | No  | No  |
| Preview, request and cancel holiday                 | Yes | No  | No  |
| Request holiday transfers and view own              | Yes | No  | No  |
| Approve/deny holiday, cancellations and transfers   | No  | Yes | No  |
| View balance overview, expired and expiring holiday | No  | Yes | No  |
| View a single employee's balance                    | No  | Yes | Yes |
| View the user list and user details                 | No  | Yes | Yes |
| Change and toggle work schedules                    | No  | Yes | Yes |
| Create users, change roles, deactivate/reactivate   | No  | No  | Yes |
| Register an employee's leave                        | No  | No  | Yes |
| Create and toggle holiday rule sets                 | No  | No  | Yes |
| Create, update and delete closed days               | No  | No  | Yes |
| View the activity log                               | No  | No  | Yes |
| Manually add monthly holiday                        | No  | No  | Yes |

* Also, there can only be one active Admin and one active Accountant at a time when users are created or changed through the application.

## Running backend locally

1. You'll need to set a JWT secret in server/API (Any random string of at least 32 chars). 
Use this command:
```bash
dotnet user-secrets set "Jwt:Secret" "your-secret-here"
```


2. On the first application startup, the backend automatically creates an initial administrator account if it does not already exist. 
Use these commands:
```bash
dotnet user-secrets set "Admin:Username" "your-admin-username"` `dotnet user-secrets set "Admin:Password" "your-admin-password"
```

3. Start the API. Use this command: `dotnet run`

The SQLite database (`db.db`) is created automatically in `server/API` on first run.
The API runs on localhost:5194

### Running the backend in a container with Docker

(The Dockerfile expects `Jwt__Secret`, `Admin__Username` and `Admin__Password` as an environment variables.)

1. Build an image of the backend. 
Use this command:
```bash
docker build -t business-esb-backend .
```

2. Run the image - remember your JWT secret and admin credentials. 
Use this command: 
```bash
docker run --rm --name business-esb-backend -p 127.0.0.1:4000:4000 \
  -e Jwt__Secret="your-secret-here" \
  -e Admin__Username="your-admin-username" \
  -e Admin__Password="your-admin-password" \
  business-esb-backend
```


## Running frontend locally

* The client calls the backend through `/api`. The frontend server (`client/src/index.ts`) forwards `/api/*` to the address in `BACKEND_URL` (default `localhost:5194`).


1. Install dependencies:

```bash
bun install
```

2. Start a development server:

```bash
bun run dev
```

3. Start a production server:

```bash
bun run start
```


### Running the frontend in a container with Docker

1. Build an image of the frontend.
Use this command:
```bash
docker build -t business-esb-frontend .
 ```

2. Run the image.
Use this command:
```bash
docker run --rm \
  --name business-esb-frontend \
  -p 3000:3000 \
  -e BACKEND_URL="https://your-backend-url" \
  business-esb-frontend
```

## Running using docker compose
#### Running the complete application in separate containers using docker compose

The Docker Compose file expects the same `JWT_SECRET`, `ADMIN_USERNAME` and `ADMIN_PASSWORD` as any of the other ways to run this project.

This can be done in two ways:

1. The first option is to include the secrets in the docker compose command, similarly to if you want to run any of docker files singularly, use this command:

```bash
JWT_SECRET="your-jwt-secret" \
ADMIN_USERNAME="your-admin-username" \
ADMIN_PASSWORD="your-admin-password" \
docker compose up --build
```

2. The second option is to create a .env file in the project root, next to the `/client` and `/server` directories, to hold the secrets in there. Use this as the contents of the .env file:

```
JWT_SECRET="your-jwt-secret" \
ADMIN_USERNAME="your-admin-username" \
ADMIN_PASSWORD="your-admin-password" \
```

Docker Compose reads the .env file automatically, so if you choose the second option you will be able to then just run a plain docker compose command. Use this command:

```bash
docker compose up --build
```

Docker Compose looks for both ways to set your secrets, which allows you to use either option.
There is an order to in which place Docker Compose looks for your secrets first. 
Firstly it will look for the secrets inline in the docker command, and if it doesn't find them, it will go on to look for the .env file.


## Testing

Testing in this project is separated into responsibilities, and type of tests - `/UnitTests`, `/IntegrationTests`, `/E2ETests`.

We have had the goal of catching most defects at the cheapest level. Business rules such as validation and error handling are tested as unit tests. 
Concerns that only exist when the pieces are connected (routing, authentication, authorization, cookies, database access and serialization) are tested as integration tests. 
Browser-based flows are reserved for Playwright.

All tests are run automatically by a CI pipeline (see 'Continuous Integration' further down).

### Testing strategy
We have used a Test Last (TL) approach throughout the project. A feature was implemented first, and the tests were written afterwards. 
Sometimes the tests were part of the same pull request as the feature, and sometimes they were added later in a separate pull request.
Many requirements were unclear at the start, and our understanding of the Danish holiday rules changed along the way. 

### What is tested
Beyond the happy path, the tests deliberately cover: 
* Boundary values: usernames and passwords exactly at, and one step outside, the minimum and maximum lengths. 
* Invalid input: whitespace-only usernames, unknown or numeric-but-undefined roles, and malformed password hashes. 
* Security properties: the same error message is returned for an unknown user and a wrong password, so attackers cannot discover which usernames exist. 
* Inactive users cannot log in even with the correct password. The plain-text password is never stored, and the same password gives different hashes because of the random salt. 
* Error handling: each custom exception type is mapped to the correct status code, and unexpected exceptions return a generic message, so internal details are not leaked.
* Holiday rules: boundary dates such as 31 August vs 1 September (holiday year change) and January → December of the previous year, and part-time employees earning a proportional share.

### Techniques
Tests follow the method_scenario_expectedResult naming convention, so a failing test name explains what broke. Data-driven tests ([Theory] with [InlineData] or [MemberData]) cover many input combinations without duplicating test code. 
TestPasswordHasher uses the real Argon2 implementation rather than a mock, because the point of those tests is the cryptographic behavior. 
Since each hash is deliberately slow, that class is kept small.
Logic that was hard to test (the date calculation inside the MonthlyHolidayScheduler background job) was moved into a small static method (HolidayService.PreviousMonth) 
so it can be unit tested, while the monthly holiday logic the job runs (HolidayService.AddMonthlyHolidayForAll) is covered.
On the client side, tests are written with Bun’s built-in test runner (bun:test).


### Unit tests
#### Backend unit tests
The backend unit tests are in the UnitTests project and use xUnit as the test framework and NSubstitute for mocking.
Each test class targets one production class.

Unit tests test a single class on its own, without starting the API or sending any HTTP requests. The dependencies are handled in one of two ways, depending on what the class does.

To run the backend unit tests use this command, from the root of the project:

```bash
dotnet test server/UnitTests/UnitTests.csproj
```

#### Frontend unit tests
The frontend unit tests are located in client/src/tests/unitTests and use Bun's built-in test runner (bun:test).

To run the frontend unit tests use this command, from the root of the project:

```bash
bun test client/
```


### Integration tests
The integration tests are in the IntegrationTests project. They use xUnit together with Microsoft.AspNetCore.Mvc.Testing.

Where unit tests check one class at a time, integration tests check that the parts work together. They cover two kinds of tests:

#### API tests
The API tests use `WebApplicationFactory` to start the real application in memory, with the real routing, authorization, cookie handling, error handling and a SQLite database file.
The tests then send real HTTP requests to it with an `HttpClient`, exactly as the frontend would, and check the status codes, response bodies and cookies that come back.

The database for these tests is a temporary file that is deleted before each test run, so the tests always start from an empty database.

Because the API tests share files and environment variables, test parallelization is turned off for the IntegrationTests project, so the test classes do not interfere with each other.

#### Service tests with a real database
These tests create a service directly, but connect it to a real SQLite database with the real tables, rule sets and activity log, together with a fixed clock so that the current date is always the same.
They are not run through HTTP, which makes them faster and lets them focus on business rules that depend on stored data.

To run the integration tests use this command, from the root of the project:

```bash
dotnet test server/IntegrationTests/IntegrationTests.csproj
```

Alternatively, you can use this command if you want to run the whole backend test suite - both unit and integration tests:

```bash
dotnet test server/
```


### End-To-End tests
The project uses Playwright for end-to-end (E2E) testing. 
These tests simulate real user interactions in a browser and verify that the frontend and backend work correctly together.

The E2E tests are located in the root of this project at `/tests/E2ETests`.

The E2E tests include and depend on two tests. The Health Check tests.
The Health Check tests, which check that both the frontend and backend is running, are the first tests run and if they fail the rest won't run.

To run the E2E tests follow these steps:
1. Create a .env file inside `/tests/E2ETests` with the following environment variables:
```bash
E2E_EMPLOYEE_USERNAME=your-employee-username
E2E_EMPLOYEE_PASSWORD=your-employee-password
```

2. Run the backend
3. Run the frontend

4. Install PlayWright dependencies
run `npx playwright install` from `/tests/E2ETests`
5. Run the E2E tests
run `npx playwright test`


### Manual- and Smoke Testing
In addition to our automated tests, we have continuously performed manual testing of the different layers and external components throughout the development of the project.

Our manual testing has primarily followed a smoke testing approach.
'Smoke Testing' is based upon the idea of testing by priority - Testing the most critical parts and core functionalities of the system, to ensure that the essential features continue to work as expected throughout development.

Consequently, some parts and features have been tested more than others, depending on their importance to the overall functionality of the system.


## Continuous Integration (CI)

A GitHub Actions workflow (pipeline-tests.yml) runs on every push and pull request to main.

The pipeline-tests workflow contains three jobs:
* Frontend tests: installs dependencies with a frozen lockfile (`bun install --frozen-lockfile`) and runs bun test. 
* Backend tests: restores dependencies, builds and runs dotnet test for the whole solution, which executes both the unit and integration tests.
* Playwright E2E tests: Runs end-to-end tests using Playwright to verify the interaction between the frontend and backend. This job depends on both the frontend and backend test jobs to pass successfully.

The frontend and backend jobs run independently, which allows them to be run in parallel. After both job passes, the E2E job runs, ensuring that individual components pass their tests before testing the fullstack flow.

Because the pipeline runs on pull requests, a change that breaks an existing test is detected before it is merged.


## Continuous Deployment (CD)
This project uses GitHub Actions to automate the deployment of both the frontend and backend of this project.

The automation is done via a separate workflow (deployment.yml) when the CI workflow completes successfully following a push to main.

The deployment workflow contains two steps:
1. Backend deployment: The backend is deployed to Fly.io first. It uses the backend Dockerfile and its Fly.io configuration (fly.toml)
2. Frontend deployment: The frontend is deployed second and is dependent on the success of the backend's deployment, this makes sure that a frontend that isn't supported by the deployed backend can be deployed. It uses the frontend Dockerfile and its Fly.io configuration (fly.toml)

By automation the deployment process, changes merged into `main` branch can be deployed without manually having to build and deploy each new version.


## Environments

| Environment | Where                    | Database                               | Notes                                                                          |
|-------------|--------------------------|----------------------------------------|--------------------------------------------------------------------------------|
| Development | Each developer's machine | Local SQLite file (`server/API/db.db`) | `ASPNETCORE_ENVIRONMENT=Development`, demo data seeded                         |
| Test (CI)   | GitHub Actions runners   | Temporary SQLite file per test run     | Secrets from GitHub repository secrets                                         |
| Production  | Fly.io (arn, Stockholm)  | PostgreSQL on Render                   | `ASPNETCORE_ENVIRONMENT=Production`, HTTPS forced, secrets from Fly.io secrets |


### How the database is selected
- If `ConnectionStrings:Postgres` is set, PostgreSQL is used. This connection string only exists as a Fly.io secret (`ConnectionStrings__Postgres`) and is never stored in the repository or in any appsettings file.
- Otherwise SQLite is used (`ConnectionStrings:Db`). This is the case for local development, the CI tests and docker-compose.
- In production, `Database__RequirePostgres=true` is set in `fly.toml`. If the Postgres connection string is missing, the application refuses to start instead of silently falling back to a non-persistent SQLite file on the Fly.io machine.


### Testing vs production environments 
The test environment uses SQLite, while production uses PostgreSQL. This keeps the tests fast, free and independent of any external server, and every test run is isolated because it gets its own temporary database file. 


### Secrets per environment
| Environment | Where the secrets are stored                    |
|-------------|-------------------------------------------------|
| Development | .NET user-secrets on each developer's machine   |
| Test (CI)   | GitHub repository secrets                       |
| Production  | Fly.io secrets (incl. the database connection)  |


## Database
This project uses a relational database to persist application data. 
Thereby, the project is designed to use PostgreSQL as its production database, while SQLite is currently used for local development and testing.

Using SQLite during development provides a lightweight database solution that does not require a separate and/or centralized database server. 
Therefore, this also allows every dev to have their own database to test and to modify in any way - without it causing issues for other devs or the production database.

Furthermore, this project uses linq2db as its Object-Relational Mapper (ORM). 
Which allows us to work with database records as C# objects instead of manually writing SQL statements for every database operation. 
It provides a mapping between the application's entity classes and the corresponding database tables.

### Database Seeding
The database is seeded automatically every time the backend starts, so a fresh installation works without any manual SQL or import steps.
Seeding happens in two places in the code, depending on what the seed data needs in order to be created:

| Location                     | Seeds                                                           | Runs                     |
|------------------------------|-----------------------------------------------------------------|--------------------------|
| Infrastructure (`Infra/Seed`) | Roles, the initial holiday rule set and the public holidays   | Always                   |
| API (`API/Seed`)             | The initial admin account and demo data                         | Admin: always. Demo data: only in development. |

All seeders are idempotent meaning they check whether the data already exists before inserting anything,
so restarting the application never creates duplicates and never overwrites data.

#### 1. Infrastructure layer: reference data
These seeders are static classes in `Infra/Seed`, coordinated by `DbInitializer`. They create the tables (if they do not exist) and insert the data the system cannot work without.
They only need database access, which is why they belong in the Infrastructure layer.

#### 2. API layer: admin account and demo data
These seeders are classes in `API/Seed`. They are registered in dependency injection and run from `Program.cs` after the Infrastructure seeding.
They are in the API layer because they need things the Infrastructure layer does not know about: configuration values, password hashing and the services from the Service layer.


## Sustainability
In this project, sustainability has been considered through several aspects.

### Frontend Performance
To measure our frontend's performance, we have used Google Lighthouse, from which you can see the results here:

<img width="401" height="156" alt="3rd-sem-exam-lighthouse-report" src="https://github.com/user-attachments/assets/273cad61-3f89-4530-8720-06b66b29dabc" />


### Efficiency
Efficiency measured as 'Big O' is another important aspect of sustainability. 
The goal has been to favor efficient complexity of operations - meaning that we strive to use the most effective processing, particularly when working with collections, database results and datasets.


### Database Efficiency
Database efficiency is important because unnecessary database operations can increase processing time and resource usage. 

Queries should be designed to retrieve only the data required by the application and avoid unnecessary database calls or processing. 
This helps keep data access efficient and supports the application's ability to handle larger amounts of data.


## Future improvements
* To implement a public Danish holiday api from which the backend would be able to retrieve Danish holidays.
* To break up `HolidayDb` into more responsibilities similar to what we have done with `LoginDb`. The services currently query `HolidayDb` directly with LINQ, so they depend on a concrete class in the Infrastructure layer. With more time, we would introduce repositories with interfaces (e.g. `IHolidayRequestRepository` with methods like `GetPending()`), as we already did for `LoginDb` with `ILoginDb`.


## AI Disclosure
#### AI-generated files
No project files have been generated entirely by AI. AI has been used as a supplementary tool to assist with smaller code suggestions, examples, and explanations during development. All implementations have been reviewed, adapted, and implemented by us. Examples of this could be in some of our tests throughout the project.

#### AI for feedback
AI was used as a learning tool to explain concepts, to review selected code snippets and provide feedback on potential improvements, readability, structure, and best practices. The suggestions were evaluated by us before being applied, if at all being applied.

#### AI for brainstorming
AI has been used as a brainstorming tool to consider options on ideas proposed by the team, explore possible solutions, discuss technical approaches, and consider alternative implementations during the development process. Any and all final decisions were made by ourselves and not an AI.

#### AI for generating text
AI has been used to assist with wording, grammar, and structuring parts of the project documentation, including README descriptions. The generated suggestions were reviewed and adjusted to accurately reflect our work.
