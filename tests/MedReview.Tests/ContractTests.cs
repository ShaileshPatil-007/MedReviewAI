using System.Text.Json;
using Shared.Core.Contracts;
using Shared.Core.Serialization;

namespace MedReview.Tests;

public class ContractTests
{
    private static readonly DateTimeOffset Received = new(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Deadlines_follow_the_rule()
    {
        Assert.Equal(Received.AddHours(72), ReviewDeadline.For(ReviewUrgency.Expedited, Received));
        Assert.Equal(Received.AddDays(7), ReviewDeadline.For(ReviewUrgency.Standard, Received));
    }

    [Fact]
    public void The_system_has_no_way_to_recommend_a_denial()
    {
        Assert.DoesNotContain(
            Enum.GetNames<RecommendedAction>(),
            name => name.Contains("den", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Events_use_camel_case_and_string_enums()
    {
        var payload = JsonSerializer.SerializeToElement(new { memberId = "MBR-1001" }, AppJson.Options);
        var evt = WorkflowEvent.Create(
            Guid.NewGuid(), WorkflowEventKind.ToolCall, "Coverage Agent", "get_member_eligibility", payload: payload);

        var json = JsonSerializer.Serialize(evt, AppJson.Options);

        Assert.Contains("\"kind\":\"toolCall\"", json);
        Assert.Contains("\"memberId\":\"MBR-1001\"", json);
        Assert.Equal(evt.EventId, JsonSerializer.Deserialize<WorkflowEvent>(json, AppJson.Options)!.EventId);
    }

    [Fact]
    public void Numeric_enum_values_are_rejected()
    {
        Assert.Throws<JsonException>(
            () => JsonSerializer.Deserialize<LineOfBusiness>("1", AppJson.Options));
    }
}
