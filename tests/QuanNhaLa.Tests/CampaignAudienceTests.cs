using QuanNhaLa.Helpers;
using QuanNhaLa.Models;
using Xunit;

namespace QuanNhaLa.Tests;

public class CampaignAudienceTests
{
    static readonly DateTime Today = new(2026, 12, 15);

    static CampaignCandidate Candidate(int id, int visits = 0, decimal spent = 0,
        DateTime? lastVisit = null, bool account = false, bool voucher = false) =>
        new(id, "Khách " + id, "090000000" + id, visits, spent, lastVisit, account, voucher);

    [Fact]
    public void Filter_KeepsEverythingWhenNoCondition()
    {
        var source = new[]
        {
            Candidate(1, 1),
            Candidate(2, 20, 20_000_000),
        };

        var result = CampaignAudience.Filter(source, new CampaignFilter(), Today);

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void Filter_ByTier_KeepsOnlyMatchingTier()
    {
        var source = new[]
        {
            Candidate(1, 1),                 // Mới
            Candidate(2, 5),                 // Thân thiết
            Candidate(3, 12),                // VIP
        };

        var result = CampaignAudience.Filter(source, new CampaignFilter { Tier = "VIP" }, Today);

        Assert.Single(result);
        Assert.Equal(3, result[0].Id);
    }

    [Fact]
    public void Filter_NeverVisited_ExcludesVisitedCustomers()
    {
        var source = new[]
        {
            Candidate(1),
            Candidate(2, 1, lastVisit: Today.AddDays(-5)),
        };

        var result = CampaignAudience.Filter(source, new CampaignFilter { LastVisit = CampaignFilter.NeverVisit }, Today);

        Assert.Single(result);
        Assert.Equal(1, result[0].Id);
    }

    [Fact]
    public void Filter_InactivityDays_KeepsCustomersWhoHaveNotReturned()
    {
        var source = new[]
        {
            Candidate(1, 1, lastVisit: Today.AddDays(-10)),  // ghé gần đây -> loại
            Candidate(2, 1, lastVisit: Today.AddDays(-45)),  // lâu rồi -> giữ
            Candidate(3),                                    // chưa từng ghé -> giữ
        };

        var result = CampaignAudience.Filter(source, new CampaignFilter { LastVisit = "30" }, Today);

        Assert.Equal(2, result.Count);
        Assert.DoesNotContain(result, c => c.Id == 1);
    }

    [Fact]
    public void Filter_OnlyWithAccountAndExcludeVoucher_CombinesConditions()
    {
        var source = new[]
        {
            Candidate(1, account: true, voucher: false),
            Candidate(2, account: true, voucher: true),
            Candidate(3, account: false, voucher: false),
        };

        var result = CampaignAudience.Filter(source,
            new CampaignFilter { OnlyWithAccount = true, ExcludeUsableVoucher = true }, Today);

        Assert.Single(result);
        Assert.Equal(1, result[0].Id);
    }

    [Fact]
    public void Describe_SummarisesFilter()
    {
        var text = CampaignAudience.Describe(new CampaignFilter
        {
            Tier = "VIP",
            LastVisit = "60",
            OnlyWithAccount = true,
            ExcludeUsableVoucher = true,
        });

        Assert.Contains("VIP", text);
        Assert.Contains("60 ngày", text);
        Assert.Contains("tài khoản", text);
        Assert.Contains("voucher", text);
    }
}
