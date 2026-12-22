# ThinkSchool-OmKadu

## CI status

Each badge belongs to one piece and turns green only when that piece's integration tests pass.
Pieces without a badge have no CI yet.

| Day | Piece | CI |
|-----|-------|----|
| day-1 | piece-4 (Order API refactor) | [![Day-1 Piece-4 CI](https://github.com/omkadu8767/ThinkSchool-OmKadu/actions/workflows/day1-piece4-ci.yml/badge.svg?branch=main)](https://github.com/omkadu8767/ThinkSchool-OmKadu/actions/workflows/day1-piece4-ci.yml) |
| day-3 | piece-3 | [![Day-3 Piece-3 CI](https://github.com/omkadu8767/ThinkSchool-OmKadu/actions/workflows/day3-piece3-ci.yml/badge.svg?branch=main)](https://github.com/omkadu8767/ThinkSchool-OmKadu/actions/workflows/day3-piece3-ci.yml) |
| day-3 | piece-5 (unit tests) | [![Day-3 Piece-5 CI](https://github.com/thinkbridge-rnd/ThinkSchool_OmKadu/actions/workflows/day3-piece5-ci.yml/badge.svg?branch=main)](https://github.com/thinkbridge-rnd/ThinkSchool_OmKadu/actions/workflows/day3-piece5-ci.yml) |
| day-3 | piece-7 (SQL Server + Testcontainers) | [![Day-3 Piece-7 CI](https://github.com/thinkbridge-rnd/ThinkSchool_OmKadu/actions/workflows/day3-piece7-ci.yml/badge.svg?branch=main)](https://github.com/thinkbridge-rnd/ThinkSchool_OmKadu/actions/workflows/day3-piece7-ci.yml) |
| day-4 | piece-1 (CI + GitHub Actions) | [![Day-4 Piece-1 CI](https://github.com/thinkbridge-rnd/ThinkSchool_OmKadu/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/thinkbridge-rnd/ThinkSchool_OmKadu/actions/workflows/ci.yml) |
| day-4 | piece-2 (80% coverage gate) | [![Day-4 Piece-2 CI](https://github.com/thinkbridge-rnd/ThinkSchool_OmKadu/actions/workflows/day4-piece2-ci.yml/badge.svg?branch=main)](https://github.com/thinkbridge-rnd/ThinkSchool_OmKadu/actions/workflows/day4-piece2-ci.yml) |

<!--
Adding CI for another piece (example: day-3 piece-4):
1. Copy .github/workflows/day3-piece3-ci.yml to .github/workflows/day3-piece4-ci.yml
2. In the copy, replace every "Piece-3"/"piece3"/"piece-3" with the new piece
   (name, paths, working-directory, concurrency group, artifact name).
3. Add a row to the table above, using the new file name in both badge URLs.
-->

## Authentication Testing

The project includes tests for:
- JWT authentication
- Microsoft Entra ID authentication
- Authorization policies
- Claims-based authorization
- Integration testing

Run the tests using:

```bash
dotnet test

#Login for Entra ID(kaduom444@gmail.com)
```bash
az logout
az account clear
az login --tenant <tenant-id-or-domain> --allow-no-subscriptions
az account get-access-token --resource https://graph.microsoft.com --query accessToken -o tsv