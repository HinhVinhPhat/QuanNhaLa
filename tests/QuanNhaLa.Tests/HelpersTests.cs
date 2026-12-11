using QuanNhaLa.Helpers;
using QuanNhaLa.Models;
using Xunit;

namespace QuanNhaLa.Tests;

public class CustomerTierTests
{
    [Theory]
    [InlineData(0, 0, "Mới")]
    [InlineData(3, 4_999_999, "Mới")]
    [InlineData(4, 0, "Thân thiết")]
    [InlineData(9, 4_999_999, "Thân thiết")]
    [InlineData(10, 0, "VIP")]
    [InlineData(0, 5_000_000, "VIP")]
    [InlineData(20, 10_000_000, "VIP")]
    public void Of_ClassifiesByVisitsAndSpending(int visits, decimal spent, string expected) =>
        Assert.Equal(expected, CustomerTier.Of(visits, spent));

    [Fact]
    public void Of_PrefersVipWhenEitherThresholdIsReached() =>
        Assert.Equal("VIP", CustomerTier.Of(CustomerTier.VipVisits, 0));

    [Theory]
    [InlineData("VIP", "text-bg-danger")]
    [InlineData("Thân thiết", "text-bg-primary")]
    [InlineData("Mới", "text-bg-light border")]
    [InlineData("Khác", "text-bg-light border")]
    public void Badge_MapsTierToBootstrapClass(string tier, string expected) =>
        Assert.Equal(expected, CustomerTier.Badge(tier));
}

public class BirthdayHelperTests
{
    [Fact]
    public void Next_ReturnsThisYear_WhenBirthdayIsAhead()
    {
        var next = BirthdayHelper.Next(new DateOnly(1990, 8, 15), new DateTime(2026, 3, 1));
        Assert.Equal(new DateTime(2026, 8, 15), next);
    }

    [Fact]
    public void Next_ReturnsToday_WhenBirthdayIsToday()
    {
        var next = BirthdayHelper.Next(new DateOnly(1990, 3, 1), new DateTime(2026, 3, 1));
        Assert.Equal(new DateTime(2026, 3, 1), next);
    }

    [Fact]
    public void Next_RollsToNextYear_WhenBirthdayPassed()
    {
        var next = BirthdayHelper.Next(new DateOnly(1990, 1, 2), new DateTime(2026, 12, 31));
        Assert.Equal(new DateTime(2027, 1, 2), next);
    }

    [Fact]
    public void Next_UsesFeb28_ForFeb29BirthdayInCommonYear()
    {
        var next = BirthdayHelper.Next(new DateOnly(2000, 2, 29), new DateTime(2026, 1, 1));
        Assert.Equal(new DateTime(2026, 2, 28), next);
    }

    [Fact]
    public void Next_UsesFeb29_ForFeb29BirthdayInLeapYear()
    {
        var next = BirthdayHelper.Next(new DateOnly(2000, 2, 29), new DateTime(2028, 1, 1));
        Assert.Equal(new DateTime(2028, 2, 29), next);
    }
}

public class StarsTests
{
    [Theory]
    [InlineData(1, "★☆☆☆☆")]
    [InlineData(4, "★★★★☆")]
    [InlineData(5, "★★★★★")]
    public void Of_RendersFilledAndEmptyStars(int rating, string expected) =>
        Assert.Equal(expected, Stars.Of(rating));

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(6)]
    public void Of_RendersDash_WhenRatingIsOutOfRange(int? rating) =>
        Assert.Equal("—", Stars.Of(rating));
}

public class FeedbackOverdueTests
{
    static Feedback Make(string status, DateTime due) =>
        new() { Status = status, DueDate = due };

    [Fact]
    public void NewFeedback_PastDue_IsOverdue() =>
        Assert.True(Make(FeedbackStatus.New, DateTime.Now.AddMinutes(-5)).IsOverdue);

    [Fact]
    public void ProcessingFeedback_PastDue_IsOverdue() =>
        Assert.True(Make(FeedbackStatus.Processing, DateTime.Now.AddMinutes(-5)).IsOverdue);

    [Fact]
    public void ResolvedFeedback_PastDue_IsNotOverdue() =>
        Assert.False(Make(FeedbackStatus.Resolved, DateTime.Now.AddMinutes(-5)).IsOverdue);

    [Fact]
    public void ClosedFeedback_PastDue_IsNotOverdue() =>
        Assert.False(Make(FeedbackStatus.Closed, DateTime.Now.AddMinutes(-5)).IsOverdue);

    [Fact]
    public void NewFeedback_DueLater_IsNotOverdue() =>
        Assert.False(Make(FeedbackStatus.New, DateTime.Now.AddHours(1)).IsOverdue);
}

public class LabelsTests
{
    [Theory]
    [InlineData(FeedbackTypes.Complaint, "Khiếu nại")]
    [InlineData(FeedbackTypes.Suggestion, "Góp ý")]
    [InlineData(FeedbackTypes.Praise, "Khen ngợi")]
    public void FeedbackTypeName_ReturnsVietnameseLabel(string key, string expected) =>
        Assert.Equal(expected, Labels.FeedbackTypeName(key));

    [Theory]
    [InlineData(CareStatus.Pending, "Chờ thực hiện")]
    [InlineData(FeedbackStatus.Resolved, "Đã giải quyết")]
    public void StatusName_ReturnsVietnameseLabel(string key, string expected) =>
        Assert.Equal(expected, Labels.StatusName(key));

    [Fact]
    public void UnknownKey_FallsBackToKey() =>
        Assert.Equal("Whatever", Labels.SourceName("Whatever"));

    [Fact]
    public void NullKey_ReturnsEmpty() =>
        Assert.Equal("", Labels.RoleName(null));

    [Fact]
    public void Badge_UnknownKey_UsesNeutralClass() =>
        Assert.Equal("text-bg-light", Labels.Badge("unknown"));
}

public class LoginThrottleTests
{
    [Fact]
    public void FiveFailures_LockTheKey()
    {
        var throttle = new LoginThrottle();
        var key = LoginThrottle.Key("QuanLy", "127.0.0.1");

        Assert.Equal(4, throttle.Fail(key));
        Assert.Equal(3, throttle.Fail(key));
        Assert.Equal(2, throttle.Fail(key));
        Assert.Equal(1, throttle.Fail(key));
        Assert.Equal(0, throttle.Fail(key));

        Assert.True(throttle.IsLocked(key, out var remaining));
        Assert.True(remaining > TimeSpan.Zero);
        Assert.True(remaining <= LoginThrottle.LockTime);
    }

    [Fact]
    public void OtherKeys_AreNotLocked()
    {
        var throttle = new LoginThrottle();
        for (var i = 0; i < LoginThrottle.MaxFailures; i++)
            throttle.Fail(LoginThrottle.Key("quanly", "10.0.0.1"));

        Assert.False(throttle.IsLocked(LoginThrottle.Key("quanly", "10.0.0.2"), out _));
        Assert.False(throttle.IsLocked(LoginThrottle.Key("nhanvien1", "10.0.0.1"), out _));
    }

    [Fact]
    public void Reset_ClearsFailures()
    {
        var throttle = new LoginThrottle();
        var key = LoginThrottle.Key("quanly", "127.0.0.1");
        for (var i = 0; i < LoginThrottle.MaxFailures; i++) throttle.Fail(key);

        throttle.Reset(key);

        Assert.False(throttle.IsLocked(key, out _));
        Assert.Equal(4, throttle.Fail(key));
    }

    [Fact]
    public void Key_IsCaseInsensitiveAndTrimsUsername() =>
        Assert.Equal(LoginThrottle.Key("quanly", "::1"), LoginThrottle.Key("  QUANLY ", "::1"));
}
