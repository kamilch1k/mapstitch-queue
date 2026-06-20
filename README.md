# MapStitch Queue

MapStitch Queue is a .NET backend planner for drone mapping pipelines. It validates image batches, estimates photogrammetry processing stages, assigns jobs to CPU/GPU workers, and explains queue rejections.

It does not perform image stitching. Instead, it models the production backend layer around a mapping pipeline: validation, cost estimation, scheduling, and API reporting.

## Quick Start

```powershell
dotnet test
dotnet run --project src/MapStitchQueue -- --plan samples/survey-batch.json
dotnet run --project src/MapStitchQueue
```

Then call the API:

```powershell
curl.exe -s -H "Content-Type: application/json" --data-binary "@samples/survey-batch.json" http://localhost:5000/api/plan
```

The sample intentionally includes one rejected job with insufficient flight overlap.

## What It Demonstrates

- image batch validation
- overlap and GPS metadata checks
- CPU/GPU worker matching
- memory and runtime estimation
- stage-by-stage queue plans
- deterministic CLI and API output

