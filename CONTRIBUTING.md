# Contributing to GTA V Extinction

Thank you for your interest in contributing to GTA V Extinction!

We welcome community contributions that improve gameplay, code quality, performance, stability, and maintainability.

## Development Workflow

All contributions must follow the project's branching strategy.

- `main`: Stable and production-ready code.
- `develop`: Integration branch for upcoming changes.
- `feature/*`: New features and functionality.
- `bugfix/*`: Bug fixes.
- `refactor/*`: Code improvements and architectural changes.
- `hotfix/*`: Critical fixes for production.
- `release/*`: Release preparation.

## Contribution Process

1. Fork the repository or create a branch from `develop`, depending on your access.
2. Create a branch using the appropriate naming convention.
3. Implement your changes.
4. Test your modifications.
5. Commit using Conventional Commits.
6. Open a Pull Request targeting `develop`.
7. Wait for review and approval before merging.

## Commit Convention

Use the following format:

`type(scope): description`

Examples:

- `feat(zombies): add new zombie behavior`
- `fix(spawn): prevent duplicate zombie spawning`
- `refactor(events): simplify event manager`
- `docs(readme): update installation instructions`
- `perf(ai): optimize zombie detection`
- `test(spawn): add spawn system tests`

## Code Quality

- Follow the existing architecture and coding conventions.
- Prefer modular, maintainable solutions.
- Avoid unnecessary complexity and duplicated logic.
- Preserve existing functionality unless a change is intentional.
- Do not introduce unrelated modifications.
- Document important architectural decisions.

## Pull Requests

Every Pull Request should:

- Explain the purpose of the changes.
- Describe the modifications made.
- Include testing information.
- Reference related Issues when applicable.
- Identify possible compatibility or performance impacts.

All contributions are subject to review by the project maintainers.

Thank you for helping improve GTA V Extinction!