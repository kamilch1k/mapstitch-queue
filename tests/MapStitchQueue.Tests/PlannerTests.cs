namespace MapStitchQueue.Tests;

using MapStitchQueue;
using Xunit;

public sealed class PlannerTests
{
    [Fact]
    public void PlanAssignsValidJob()
    {
        var plan = new StitchQueuePlanner().Plan(Scenario(Job("valid", forward: 80, side: 70)));

        Assert.True(plan.Acceptable);
        Assert.Single(plan.Assignments);
        Assert.Empty(plan.Rejections);
        Assert.True(plan.Assignments[0].EstimatedMinutes > 0);
    }

    [Fact]
    public void PlanRejectsInsufficientOverlap()
    {
        var plan = new StitchQueuePlanner().Plan(Scenario(Job("bad", forward: 50, side: 70)));

        Assert.False(plan.Acceptable);
        Assert.Empty(plan.Assignments);
        Assert.Contains(plan.Rejections, r => r.Code == "MSQ002");
    }

    [Fact]
    public void PlanRequiresGpuWhenJobRequestsGpu()
    {
        var scenario = Scenario(Job("gpu", forward: 80, side: 70) with { RequiresGpu = true }) with
        {
            Workers = [new WorkerNode("cpu", 8, 32, false, DateTimeOffset.Parse("2026-06-20T10:00:00Z"))]
        };

        var plan = new StitchQueuePlanner().Plan(scenario);

        Assert.False(plan.Acceptable);
        Assert.Contains(plan.Rejections, r => r.Code == "MSQ030");
    }

    private static StitchScenario Scenario(StitchJob job) =>
        new(
            "test",
            DateTimeOffset.Parse("2026-06-20T10:00:00Z"),
            [new WorkerNode("gpu", 16, 64, true, DateTimeOffset.Parse("2026-06-20T10:00:00Z"))],
            [job],
            new PlannerRules(72, 60, 4, 2, 3));

    private static StitchJob Job(string id, double forward, double side) =>
        new(
            id,
            "orthomosaic",
            10,
            DateTimeOffset.Parse("2026-06-20T10:00:00Z"),
            [
                Image("a"),
                Image("b"),
                Image("c"),
                Image("d")
            ],
            forward,
            side,
            RequiresGpu: false);

    private static ImageAsset Image(string name) =>
        new(name, 18, 24, new GeoTag(39.93, 32.86, 90));
}

