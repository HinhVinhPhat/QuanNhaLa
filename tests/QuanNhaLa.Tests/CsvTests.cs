using System.Text;
using QuanNhaLa.Helpers;
using Xunit;

namespace QuanNhaLa.Tests;

public class CsvTests
{
    static List<string[]> Parse(string text) => Csv.Parse(new StringReader(text));

    [Fact]
    public void Parse_SplitsPlainRows()
    {
        var rows = Parse("a,b,c\r\nd,e,f\r\n");
        Assert.Equal(2, rows.Count);
        Assert.Equal(new[] { "a", "b", "c" }, rows[0]);
        Assert.Equal(new[] { "d", "e", "f" }, rows[1]);
    }

    [Fact]
    public void Parse_HandlesQuotedCommas()
    {
        var rows = Parse("\"Nguyễn Văn A\",\"12 Lê Lợi, Q.1\",0901234567\n");
        Assert.Single(rows);
        Assert.Equal("12 Lê Lợi, Q.1", rows[0][1]);
    }

    [Fact]
    public void Parse_HandlesEscapedQuotes()
    {
        var rows = Parse("\"Anh \"\"Ba\"\" Tèo\",x\n");
        Assert.Equal("Anh \"Ba\" Tèo", rows[0][0]);
        Assert.Equal("x", rows[0][1]);
    }

    [Fact]
    public void Parse_HandlesNewlinesInsideQuotes()
    {
        var rows = Parse("\"dòng 1\ndòng 2\",b\n");
        Assert.Single(rows);
        Assert.Equal("dòng 1\ndòng 2", rows[0][0]);
    }

    [Fact]
    public void Parse_KeepsLastRowWithoutTrailingNewline()
    {
        var rows = Parse("a,b\nc,d");
        Assert.Equal(2, rows.Count);
        Assert.Equal(new[] { "c", "d" }, rows[1]);
    }

    [Fact]
    public void Parse_ReturnsEmptyFieldForBlankLine()
    {
        var rows = Parse("a\n\nb\n");
        Assert.Equal(3, rows.Count);
        Assert.Equal("b", rows[2][0]);
    }

    [Theory]
    [InlineData("abc", "abc")]
    [InlineData("a,b", "\"a,b\"")]
    [InlineData("a\"b", "\"a\"\"b\"")]
    [InlineData("a\nb", "\"a\nb\"")]
    [InlineData(null, "")]
    public void Escape_QuotesOnlyWhenNeeded(string? value, string expected) =>
        Assert.Equal(expected, Csv.Escape(value));

    [Fact]
    public void ToFileBytes_StartsWithUtf8Bom()
    {
        var bytes = Csv.ToFileBytes(new[] { new[] { "Họ tên", "SĐT" } });
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3).ToArray());
    }

    [Fact]
    public void ToFileBytes_RoundTripsThroughParser()
    {
        var source = new[]
        {
            new[] { "Họ tên", "Địa chỉ", "Ghi chú" },
            new[] { "Nguyễn Văn A", "12 Lê Lợi, Q.1", "Câu \"đặc biệt\"" },
            new[] { "Trần Thị B", "", "dòng 1\ndòng 2" },
        };

        var text = Encoding.UTF8.GetString(Csv.ToFileBytes(source)).TrimStart('\uFEFF');
        var parsed = Parse(text);

        Assert.Equal(source.Length, parsed.Count);
        for (var i = 0; i < source.Length; i++)
            Assert.Equal(source[i], parsed[i]);
    }
}
