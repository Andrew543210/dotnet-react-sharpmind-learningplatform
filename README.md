# SharpMind

A learning platform with free IT courses in Ukrainian: lessons, tests, practical work graded by a mentor, and certificates that anyone can check.

## Run it

You need the .NET 10 SDK, Node.js 24 and Docker.

```bash
node scripts/setup.mjs --demo
node scripts/run.mjs api
```

The first command creates a local `.env` with random passwords, starts PostgreSQL and fills it with the courses and demo accounts. The second one starts the API.

## Test it

```bash
node scripts/test-backend.mjs
```

The API tests create their own temporary databases on the same server and drop them at the end.
