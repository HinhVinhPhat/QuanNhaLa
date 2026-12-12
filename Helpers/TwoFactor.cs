using OtpNet;
using QRCoder;

namespace QuanNhaLa.Helpers;

/// <summary>Tiện ích xác thực hai lớp TOTP (Google Authenticator, Microsoft Authenticator...).</summary>
public static class TwoFactorAuth
{
    public const string Issuer = "Quan Nha La";
    const int CodeLength = 6;

    public static string NewSecret() =>
        Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(20));

    public static bool VerifyCode(string? secret, string? code)
    {
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(code)) return false;
        var cleaned = new string(code.Where(char.IsDigit).ToArray());
        if (cleaned.Length != CodeLength) return false;

        var totp = new Totp(Base32Encoding.ToBytes(secret));
        // Chấp nhận lệch 1 bước (30 giây) để không lỗi khi đồng hồ máy lệch nhẹ.
        return totp.VerifyTotp(cleaned, out _, new VerificationWindow(1, 1));
    }

    public static List<string> NewRecoveryCodes(int count = 8) =>
        Enumerable.Range(0, count).Select(_ => FormatCode()).ToList();

    static string FormatCode()
    {
        var raw = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        return raw[..5] + "-" + raw[5..];
    }

    public static string Normalize(string code) =>
        new string(code.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

    /// <summary>Băm toàn bộ mã dự phòng để lưu CSDL; mã gốc chỉ hiện một lần cho người dùng.</summary>
    public static string HashRecoveryCodes(IEnumerable<string> codes) =>
        string.Join(";", codes.Select(c => PasswordHelper.Hash(Normalize(c))));

    /// <summary>Thử dùng một mã dự phòng. Nếu đúng, trả về chuỗi mã còn lại đã băm.</summary>
    public static bool TryUseRecoveryCode(string? stored, string input, out string? remaining)
    {
        remaining = stored;
        if (string.IsNullOrWhiteSpace(stored) || string.IsNullOrWhiteSpace(input)) return false;

        var normalized = Normalize(input);
        var hashes = stored.Split(';', StringSplitOptions.RemoveEmptyEntries).ToList();
        for (var i = 0; i < hashes.Count; i++)
        {
            if (!PasswordHelper.Verify(normalized, hashes[i])) continue;
            hashes.RemoveAt(i);
            remaining = hashes.Count == 0 ? null : string.Join(";", hashes);
            return true;
        }
        return false;
    }

    public static string QrDataUri(string account, string secret)
    {
        var uri = $"otpauth://totp/{Uri.EscapeDataString(Issuer)}:{Uri.EscapeDataString(account)}" +
                  $"?secret={secret}&issuer={Uri.EscapeDataString(Issuer)}&digits=6&period=30";
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(uri, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data).GetGraphic(8);
        return "data:image/png;base64," + Convert.ToBase64String(png);
    }

    public static string FormatSecret(string secret) =>
        string.Join(" ", Enumerable.Range(0, (secret.Length + 3) / 4)
            .Select(i => secret.Substring(i * 4, Math.Min(4, secret.Length - i * 4))));
}
