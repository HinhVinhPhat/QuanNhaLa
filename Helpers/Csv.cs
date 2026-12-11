using System.Text;

namespace QuanNhaLa.Helpers;

/// <summary>
/// Đọc/ghi CSV kiểu RFC 4180: phân cách bằng dấu phẩy, ô có ngoặc kép thì bọc "..." và nhân đôi ".
/// Ghi kèm BOM để Excel mở đúng tiếng Việt.
/// </summary>
public static class Csv
{
    public static byte[] ToFileBytes(IEnumerable<string[]> rows)
    {
        var sb = new StringBuilder();
        foreach (var row in rows)
            sb.AppendLine(string.Join(",", row.Select(Escape)));

        // GetBytes() không tự thêm BOM — Excel chỉ nhận đúng tiếng Việt khi có BOM.
        var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        return encoding.GetPreamble().Concat(encoding.GetBytes(sb.ToString())).ToArray();
    }

    public static string Escape(string? value)
    {
        value ??= "";
        return value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r')
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;
    }

    /// <summary>Đọc toàn bộ dòng dữ liệu (giữ cả dòng trống để báo lỗi đúng số dòng).</summary>
    public static List<string[]> Parse(TextReader reader)
    {
        var rows = new List<string[]>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;

        while (true)
        {
            var read = reader.Read();
            if (read == -1) break;
            var ch = (char)read;

            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (reader.Peek() == '"') { field.Append('"'); reader.Read(); }
                    else inQuotes = false;
                }
                else field.Append(ch);
                continue;
            }

            switch (ch)
            {
                case '"':
                    inQuotes = true;
                    break;
                case ',':
                    fields.Add(field.ToString());
                    field.Clear();
                    break;
                case '\r':
                    break;
                case '\n':
                    fields.Add(field.ToString());
                    field.Clear();
                    rows.Add(fields.ToArray());
                    fields.Clear();
                    break;
                default:
                    field.Append(ch);
                    break;
            }
        }

        if (field.Length > 0 || fields.Count > 0)
        {
            fields.Add(field.ToString());
            rows.Add(fields.ToArray());
        }
        return rows;
    }
}
