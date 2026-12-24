# Hotel & Restaurant Software - Architecture Proposal

This workspace contains the initial architecture design for a professional Hotel & Restaurant management system built with .NET Core and Angular.

## What is included

- `Architecture.md`: Detailed architecture and solution structure
- Project roadmap for backend and frontend
- Recommended stack, design patterns, and database modeling approach

## Goals

- Use **Entity Framework Core Code First** for database design
- Apply **SOLID**, **DRY**, **Repository Pattern**, **UnitOfWork**, and **Singleton** design concepts
- Implement **global error handling middleware**, **JWT authentication**, **FluentValidation**, and **logging**
- Provide **PDF export** and **Excel/CSV export** capabilities
- Target **PostgreSQL** as the preferred database
- Build a **modern professional UI** in Angular

## Deployment

For a low-cost trial, follow [RENDER_DEPLOYMENT.md](./RENDER_DEPLOYMENT.md). For a later production deployment on AWS Lightsail with Docker Compose, Caddy-managed HTTPS, and managed PostgreSQL, follow [AWS_LIGHTSAIL_DEPLOYMENT.md](./AWS_LIGHTSAIL_DEPLOYMENT.md).

## Project notes

`Architecture.md` contains the original architecture proposal. The solution and application are already present; use the runbook for your selected hosting platform before deploying.
