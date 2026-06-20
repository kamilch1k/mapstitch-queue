namespace MapStitchQueue;

public sealed record StitchScenario(
    string Id,
    DateTimeOffset QueueStartsAt,
    IReadOnlyList<WorkerNode> Workers,
    IReadOnlyList<StitchJob> Jobs,
    PlannerRules Rules);

public sealed record WorkerNode(
    string Id,
    int CpuCores,
    double MemoryGb,
    bool HasGpu,
    DateTimeOffset AvailableAt);

public sealed record StitchJob(
    string Id,
    string Product,
    int Priority,
    DateTimeOffset SubmittedAt,
    IReadOnlyList<ImageAsset> Images,
    double ForwardOverlapPct,
    double SideOverlapPct,
    bool RequiresGpu);

public sealed record ImageAsset(
    string Name,
    double SizeMb,
    double Megapixels,
    GeoTag? GeoTag);

public sealed record GeoTag(double Lat, double Lon, double AltitudeM);

public sealed record PlannerRules(
    double MinForwardOverlapPct,
    double MinSideOverlapPct,
    int MinImages,
    double ReserveMemoryGb,
    double MaxSingleJobHours);

public sealed record QueuePlan(
    string ScenarioId,
    IReadOnlyList<JobAssignment> Assignments,
    IReadOnlyList<JobRejection> Rejections,
    QueueMetrics Metrics)
{
    public bool Acceptable => Rejections.Count == 0;
}

public sealed record JobAssignment(
    string JobId,
    string WorkerId,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    double EstimatedMinutes,
    double EstimatedMemoryGb,
    IReadOnlyList<StageEstimate> Stages);

public sealed record StageEstimate(string Name, double EstimatedMinutes);

public sealed record JobRejection(string JobId, string Code, string Reason);

public sealed record QueueMetrics(
    int AcceptedJobs,
    int RejectedJobs,
    double TotalInputGb,
    double TotalEstimatedWorkerMinutes,
    DateTimeOffset? QueueCompletesAt);

