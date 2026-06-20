namespace MapStitchQueue;

public sealed class StitchQueuePlanner
{
    public QueuePlan Plan(StitchScenario scenario)
    {
        var workerAvailability = scenario.Workers.ToDictionary(w => w.Id, w => Max(w.AvailableAt, scenario.QueueStartsAt), StringComparer.OrdinalIgnoreCase);
        var assignments = new List<JobAssignment>();
        var rejections = new List<JobRejection>();

        foreach (var job in scenario.Jobs.OrderByDescending(j => j.Priority).ThenBy(j => j.SubmittedAt))
        {
            var validation = Validate(job, scenario.Rules);
            if (validation is not null)
            {
                rejections.Add(validation);
                continue;
            }

            var estimate = Estimate(job);
            if (estimate.EstimatedHours > scenario.Rules.MaxSingleJobHours)
            {
                rejections.Add(new JobRejection(job.Id, "MSQ020", $"estimated runtime {estimate.EstimatedHours:0.0}h exceeds {scenario.Rules.MaxSingleJobHours:0.0}h limit"));
                continue;
            }

            var candidates = scenario.Workers
                .Where(worker => !job.RequiresGpu || worker.HasGpu)
                .Where(worker => worker.MemoryGb - scenario.Rules.ReserveMemoryGb >= estimate.MemoryGb)
                .Select(worker =>
                {
                    var start = Max(workerAvailability[worker.Id], job.SubmittedAt, scenario.QueueStartsAt);
                    var speedup = WorkerSpeedup(worker);
                    var minutes = estimate.Minutes / speedup;
                    return new JobAssignment(
                        job.Id,
                        worker.Id,
                        start,
                        start + TimeSpan.FromMinutes(minutes),
                        minutes,
                        estimate.MemoryGb,
                        ScaleStages(estimate.Stages, speedup));
                })
                .OrderBy(candidate => candidate.EndsAt)
                .ThenBy(candidate => candidate.EstimatedMemoryGb)
                .ToList();

            var selected = candidates.FirstOrDefault();
            if (selected is null)
            {
                rejections.Add(new JobRejection(job.Id, "MSQ030", "no worker has required GPU and memory capacity"));
                continue;
            }

            assignments.Add(selected);
            workerAvailability[selected.WorkerId] = selected.EndsAt;
        }

        return new QueuePlan(scenario.Id, assignments, rejections, Metrics(scenario, assignments, rejections));
    }

    private static JobRejection? Validate(StitchJob job, PlannerRules rules)
    {
        if (job.Images.Count < rules.MinImages)
        {
            return new JobRejection(job.Id, "MSQ001", $"job has {job.Images.Count} images, below {rules.MinImages} minimum");
        }
        if (job.ForwardOverlapPct < rules.MinForwardOverlapPct)
        {
            return new JobRejection(job.Id, "MSQ002", $"forward overlap {job.ForwardOverlapPct:0}% is below {rules.MinForwardOverlapPct:0}%");
        }
        if (job.SideOverlapPct < rules.MinSideOverlapPct)
        {
            return new JobRejection(job.Id, "MSQ003", $"side overlap {job.SideOverlapPct:0}% is below {rules.MinSideOverlapPct:0}%");
        }
        if (job.Images.Any(image => image.GeoTag is null))
        {
            return new JobRejection(job.Id, "MSQ004", "one or more images are missing GPS metadata");
        }
        if (job.Images.Any(image => image.SizeMb <= 0 || image.Megapixels <= 0))
        {
            return new JobRejection(job.Id, "MSQ005", "image size and megapixels must be positive");
        }
        return null;
    }

    private static JobEstimate Estimate(StitchJob job)
    {
        var count = job.Images.Count;
        var totalMp = job.Images.Sum(i => i.Megapixels);
        var totalGb = job.Images.Sum(i => i.SizeMb) / 1024;
        var productFactor = job.Product.ToLowerInvariant() switch
        {
            "pointcloud" => 1.35,
            "mesh" => 1.20,
            "orthomosaic" => 1.0,
            _ => 1.1
        };

        var stages = new[]
        {
            new StageEstimate("validate", Math.Max(1, count * 0.04)),
            new StageEstimate("feature-match", Math.Max(3, totalMp * 0.018 * productFactor)),
            new StageEstimate("bundle-adjust", Math.Max(4, count * Math.Log2(Math.Max(count, 2)) * 0.035 * productFactor)),
            new StageEstimate("dense-reconstruct", Math.Max(5, totalMp * 0.026 * productFactor)),
            new StageEstimate("orthorectify", Math.Max(2, totalMp * 0.010 * productFactor)),
            new StageEstimate("publish", Math.Max(1, totalGb * 1.8))
        };

        var memory = 1.5 + totalMp * 0.045 + count * 0.008;
        return new JobEstimate(stages.Sum(s => s.EstimatedMinutes), memory, stages);
    }

    private static IReadOnlyList<StageEstimate> ScaleStages(IReadOnlyList<StageEstimate> stages, double speedup) =>
        stages.Select(stage => stage with { EstimatedMinutes = stage.EstimatedMinutes / speedup }).ToList();

    private static double WorkerSpeedup(WorkerNode worker)
    {
        var cpu = Math.Sqrt(Math.Max(worker.CpuCores, 1)) / 2;
        var gpu = worker.HasGpu ? 1.45 : 1.0;
        return Math.Max(0.6, cpu * gpu);
    }

    private static QueueMetrics Metrics(StitchScenario scenario, IReadOnlyList<JobAssignment> assignments, IReadOnlyList<JobRejection> rejections)
    {
        return new QueueMetrics(
            assignments.Count,
            rejections.Count,
            scenario.Jobs.SelectMany(j => j.Images).Sum(i => i.SizeMb) / 1024,
            assignments.Sum(a => a.EstimatedMinutes),
            assignments.Count == 0 ? null : assignments.Max(a => a.EndsAt));
    }

    private static DateTimeOffset Max(params DateTimeOffset[] values) => values.Max();

    private sealed record JobEstimate(double Minutes, double MemoryGb, IReadOnlyList<StageEstimate> Stages)
    {
        public double EstimatedHours => Minutes / 60;
    }
}

