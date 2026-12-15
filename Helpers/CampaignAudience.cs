using QuanNhaLa.Models;

namespace QuanNhaLa.Helpers;

/// <summary>Một khách đủ điều kiện xét vào tệp nhận ưu đãi của chiến dịch.</summary>
public record CampaignCandidate(
    int Id,
    string FullName,
    string Phone,
    int VisitCount,
    decimal TotalSpent,
    DateTime? LastVisit,
    bool HasAccount,
    bool HasUsableVoucher);

/// <summary>Điều kiện chọn tệp khách cho chiến dịch ưu đãi.</summary>
public class CampaignFilter
{
    public const string AnyTier = "all";
    public const string AnyVisit = "any";
    public const string NeverVisit = "never";

    /// <summary>all | New | Thân thiết | VIP (theo hạng khách).</summary>
    public string Tier { get; set; } = AnyTier;

    /// <summary>any | never | 30 | 60 | 90 (số ngày chưa ghé tối thiểu).</summary>
    public string LastVisit { get; set; } = AnyVisit;

    /// <summary>Chỉ chọn khách đã có tài khoản để nhận thông báo trong ứng dụng.</summary>
    public bool OnlyWithAccount { get; set; }

    /// <summary>Bỏ qua khách đang có voucher còn dùng được (tránh dồn ưu đãi).</summary>
    public bool ExcludeUsableVoucher { get; set; }
}

/// <summary>Lọc tệp khách của chiến dịch, tách riêng để kiểm thử không cần CSDL.</summary>
public static class CampaignAudience
{
    public static readonly string[] Tiers = [CampaignFilter.AnyTier, "Mới", "Thân thiết", "VIP"];
    public static readonly string[] LastVisitOptions = [CampaignFilter.AnyVisit, CampaignFilter.NeverVisit, "30", "60", "90"];

    public static bool IsValidTier(string? tier) => tier is not null && Tiers.Contains(tier);
    public static bool IsValidLastVisit(string? value) => value is not null && LastVisitOptions.Contains(value);

    public static List<CampaignCandidate> Filter(IEnumerable<CampaignCandidate> source,
        CampaignFilter filter, DateTime today)
    {
        var tier = IsValidTier(filter.Tier) ? filter.Tier : CampaignFilter.AnyTier;
        var lastVisit = IsValidLastVisit(filter.LastVisit) ? filter.LastVisit : CampaignFilter.AnyVisit;

        return source.Where(c =>
        {
            if (tier != CampaignFilter.AnyTier && CustomerTier.Of(c.VisitCount, c.TotalSpent) != tier)
                return false;

            if (lastVisit == CampaignFilter.NeverVisit && c.LastVisit is not null)
                return false;
            if (lastVisit is not (CampaignFilter.AnyVisit or CampaignFilter.NeverVisit))
            {
                var cutoff = today.Date.AddDays(-int.Parse(lastVisit));
                if (c.LastVisit is not null && c.LastVisit.Value.Date > cutoff)
                    return false;
            }

            if (filter.OnlyWithAccount && !c.HasAccount)
                return false;
            if (filter.ExcludeUsableVoucher && c.HasUsableVoucher)
                return false;

            return true;
        }).ToList();
    }

    /// <summary>Mô tả ngắn gọn tệp khách để lưu vào chiến dịch và hiển thị lại.</summary>
    public static string Describe(CampaignFilter filter)
    {
        var parts = new List<string>
        {
            filter.Tier == CampaignFilter.AnyTier || !IsValidTier(filter.Tier)
                ? "Tất cả hạng khách"
                : "Hạng " + filter.Tier,
        };

        parts.Add(filter.LastVisit switch
        {
            CampaignFilter.NeverVisit => "chưa từng ghé quán",
            "30" or "60" or "90" => $"không ghé trong {filter.LastVisit} ngày",
            _ => "mọi lần ghé gần nhất",
        });
        if (filter.OnlyWithAccount) parts.Add("chỉ khách có tài khoản");
        if (filter.ExcludeUsableVoucher) parts.Add("không có voucher đang dùng được");
        return string.Join(" · ", parts);
    }
}
