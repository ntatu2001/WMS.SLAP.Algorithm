# WMS.SLAP.Algorithm

A .NET 8 Web API that suggests warehouse locations for a Warehouse Management System (WMS). It solves the **Storage Location Assignment Problem (SLAP)** in two cases:

- **Receipt (inbound):** chooses a storage location for each pending receipt lot.
- **Issue (outbound):** chooses the locations to pick stock from for each pending issue lot.

## How it works

### Receipt allocation

1. Each pending receipt lot is split into **sublots**. A sublot holds at most what fits in one standard location.
2. Each sublot is assigned to one location. The goal is to minimise

   `cost = movement ratio × distance to the I/O point`

   where `movement ratio = Tp / Sp` (material turnover divided by the number of locations the material uses). Fast-moving materials end up closest to the I/O point.
3. Hard constraints:
   - A location must have enough free volume for the sublot.
   - A location's level must not be above the material's `StorageLevel`.
4. Leftover sublots are consolidated into nearby locations that still have room.

Each sublot only considers its nearest feasible locations. Because of this, run time depends on the number of sublots, not on the size of the warehouse.

### Algorithms

Choose one with the `algorithmType` parameter. The value is case-insensitive.

| Value | Method |
|---|---|
| `TabuSearch` (default) | Tabu Search with relocate and swap moves |
| `GeneticAlgorithm` | Genetic Algorithm (GAF library) |
| `DifferentialEvolution` | Differential Evolution with random-key encoding |
| `Optimal` | Hungarian method, which finds the exact optimum |

### Issue allocation

Issue lots are processed in order of issue date, first come first served. Stock is picked only from the requested warehouse, starting with the location nearest the I/O point. A lot is allocated only if there is enough stock for the whole requested quantity.

## API

All endpoints are `GET` and return a JSON array.

| Endpoint | Parameters | Returns |
|---|---|---|
| `/api/ReceiptScheduling/GetReceiptLayoutScheduling` | `warehouseId`, `algorithmType` | Warehouse layout: existing stock and the suggested receipt sublots for each location |
| `/api/ReceiptScheduling/GetReceiptDetailScheduling` | `warehouseId`, `algorithmType` | One row per receipt sublot, with its location |
| `/api/IssueScheduling/GetIssueLayoutScheduling` | `warehouseId` | Warehouse layout: remaining stock and the suggested picks for each location |
| `/api/IssueScheduling/GetIssueDetailScheduling` | `warehouseId` | One row per pick, with its location |

### Errors

Errors return the body `{ "code": "...", "message": "...", "detail": ... }`. The status codes are:

| Status | When | Example `code` |
|---|---|---|
| 400 | Some lots could not be allocated. The message names the lots and gives the reason, and `detail` lists them. | `ReceiptAllocationIncomplete`, `IssueAllocationIncomplete` |
| 400 | There are no pending lots. | `NoPendingLots` |
| 400 | `algorithmType` is not a valid value. | `InvalidAlgorithmType` |
| 404 | The warehouse was not found. | `NotFound.Warehouse` |
| 500 | Unexpected error. | `Unexpected` |

## Getting started

### Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- PostgreSQL with the WMS database

### Configure the database

The app reads the connection string `ConnectionStrings:DefaultConnection` and does not start without it.

- **Development:** store it in user secrets.

  ```bash
  dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=wms;Username=postgres;Password=..."
  ```

- **Production:** set the environment variable `ConnectionStrings__DefaultConnection`.

### Run

```bash
dotnet run
```

Swagger UI is available at `http://localhost:5149/swagger` in the Development environment.

### Docker

```bash
docker build -t wms-slap .
docker run -p 8080:8080 -e ConnectionStrings__DefaultConnection="Host=...;Database=...;Username=...;Password=..." wms-slap
```

The container listens on `$PORT` if it is set (for example on Render), and on `8080` otherwise.

## Configuration

Algorithm settings are in the `SlapAlgorithm` section of `appsettings.json`:

| Setting | Default | Meaning |
|---|---|---|
| `TimeBudgetMilliseconds` | 2000 | Maximum run time for Tabu Search, GA and DE |
| `MaxIterationsWithoutImprovement` | 100 | Stop early when the result stops improving |
| `MinCandidatesPerSubLot` | 50 | Minimum number of nearest locations each sublot considers |
| `TabuMaxIterations` | 500 | Tabu Search iterations |
| `GaPopulationSize`, `GaMaxGenerations` | 50, 300 | GA population size and number of generations |
| `GaCrossoverProbability`, `GaMutationProbability`, `GaElitismPercentage` | 0.9, 0.1, 10 | GA operators |
| `DePopulationSize`, `DeMaxGenerations` | 30, 300 | DE population size and number of generations |
| `DeDifferentialWeight`, `DeCrossoverProbability` | 0.5, 0.9 | DE operators |

## Tests

```bash
dotnet test
```

The tests build warehouses in memory, so they do not need a database. They cover:

- solver correctness, including a check that the Hungarian method matches brute force;
- capacity and level constraints;
- receipt and issue allocation rules;
- error reporting.

To run the performance benchmark as well:

```bash
# bash
SLAP_BENCHMARK=1 dotnet test --filter "FullyQualifiedName~AllocationBenchmark"
# PowerShell
$env:SLAP_BENCHMARK=1; dotnet test --filter "FullyQualifiedName~AllocationBenchmark"
```

## Project structure

```
Algorithm/
  Core/            Assignment problem model, solver interface and options
  Hungarian/       Exact solver (AlgorithmType.Optimal)
  TabuSearch/      Tabu Search solver
  GeneticAlgorithms/       Genetic Algorithm solver
  DifferentialEvolutions/  Differential Evolution solver
  Allocation/      Receipt and issue allocation services
Application/       Controllers, MediatR queries and handlers, DTOs, error handling
Domain/            Entities (warehouse, location, material, lots), enums, exceptions
Infrastructure/    EF Core DbContext, configurations and repositories
tests/             xUnit test project
```
