using System.Collections.Concurrent;

namespace QuanNhaLa.Helpers;

/// <summary>
/// Đếm số lần đăng nhập sai theo tên đăng nhập + IP để chặn dò mật khẩu.
/// Lưu trong bộ nhớ nên khởi động lại ứng dụng là reset — đủ dùng cho quán nhỏ,
/// muốn bền thì chuyển sang bảng riêng hoặc Redis.
/// </summary>
public sealed class LoginThrottle
{
    public const int MaxFailures = 5;
    public static readonly TimeSpan LockTime = TimeSpan.FromMinutes(15);

    sealed class Entry
    {
        public int Failures;
        public DateTime? LockedUntil;
        public DateTime LastTouched;
    }

    readonly ConcurrentDictionary<string, Entry> _entries = new();

    public static string Key(string username, string? ip) =>
        (username.Trim().ToLowerInvariant() + "|" + (ip ?? "-"));

    public bool IsLocked(string key, out TimeSpan remaining)
    {
        remaining = TimeSpan.Zero;
        if (!_entries.TryGetValue(key, out var e)) return false;

        if (e.LockedUntil is DateTime until)
        {
            if (until > DateTime.UtcNow)
            {
                remaining = until - DateTime.UtcNow;
                return true;
            }
            // Hết hạn khóa thì cho thử lại từ đầu.
            _entries.TryRemove(key, out _);
        }
        return false;
    }

    /// <summary>Ghi nhận một lần sai. Trả về số lần còn được thử.</summary>
    public int Fail(string key)
    {
        Prune();
        var e = _entries.GetOrAdd(key, _ => new Entry());
        lock (e)
        {
            e.Failures++;
            e.LastTouched = DateTime.UtcNow;
            if (e.Failures >= MaxFailures)
            {
                e.LockedUntil = DateTime.UtcNow + LockTime;
                return 0;
            }
            return MaxFailures - e.Failures;
        }
    }

    public void Reset(string key) => _entries.TryRemove(key, out _);

    void Prune()
    {
        var cutoff = DateTime.UtcNow.AddDays(-1);
        foreach (var (key, e) in _entries)
        {
            if (e.LastTouched < cutoff && (e.LockedUntil is null || e.LockedUntil < DateTime.UtcNow))
                _entries.TryRemove(key, out _);
        }
    }
}
