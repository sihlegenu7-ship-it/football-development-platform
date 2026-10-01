# Football Development Platform

A grassroots football academy management and player development platform designed to help academies and coaches manage teams, players, training, attendance, matches, assessments, development goals, and player development history.

## Purpose

This project is being built as a production-oriented platform for youth football academies. The focus is on supporting real academy operations while preserving historical development data and helping coaches make informed decisions based on player progress over time.

## Planned technology stack

### Frontend
- Nuxt 4
- Vue 3
- TypeScript
- Composition API

### Backend
- ASP.NET Core Web API
- C#
- Entity Framework Core
- SQL Server

### Authentication and security
- ASP.NET Core Identity
- JWT
- Role-based authorization

### Documentation and testing
- Swagger/OpenAPI
- xUnit for backend testing
- GitHub for issue and pull request tracking

## Repository structure

```text
football-development-platform/
├── backend/
│   ├── GrassrootsFootball.API/
│   ├── GrassrootsFootball.Application/
│   ├── GrassrootsFootball.Domain/
│   └── GrassrootsFootball.Infrastructure/
├── frontend/
├── docs/
│   └── v1-requirements.md
├── .gitignore
├── README.md
└── .git/
```

## Current development status

This repository is currently in the project foundation phase.

- V1 requirements documentation has been created in [docs/v1-requirements.md](docs/v1-requirements.md).
- The repository structure has been established for the planned backend and frontend projects.
- No application code, API endpoints, database models, or business logic have been implemented yet.
- The work remains scoped to project setup and repository structure only.

## Architecture direction

The planned system direction is:

Nuxt 4 / Vue 3 / TypeScript
↓
ASP.NET Core Web API / C#
↓
Entity Framework Core
↓
SQL Server

The backend folders are intended to represent the following responsibilities:

- API: HTTP and API entry point
- Application: use cases and application workflows
- Domain: core models and business rules
- Infrastructure: database and external implementation concerns

This repository is intentionally structured to support future implementation work without introducing application-level code before the foundation is ready.
