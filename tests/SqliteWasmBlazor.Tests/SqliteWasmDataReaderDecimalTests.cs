using System.Globalization;

namespace SqliteWasmBlazor.Tests;

/// <summary>
/// Unit tests for <see cref="SqliteWasmDataReader.GetDecimal(int)"/>, in particular
/// the binary floating-point conversion path that .NET 11 changed to exact rounding
/// (issue #23: <c>REAL 13.33</c> reading back as <c>13.330000000000000071054273576</c>).
/// </summary>
public class SqliteWasmDataReaderDecimalTests
{
    private static SqliteWasmDataReader CreateSingleValueReader(object? value)
    {
        var result = new SqlQueryResult
        {
            ColumnNames = ["val"],
            ColumnTypes = ["REAL"],
            Rows = [[value]],
        };
        var reader = new SqliteWasmDataReader(result);
        Assert.True(reader.Read());
        return reader;
    }

    [Theory]
    [InlineData(13.33d, "13.33")]
    [InlineData(1.23d, "1.23")]
    [InlineData(19.99d, "19.99")]
    [InlineData(-42.75d, "-42.75")]
    [InlineData(0.0d, "0")]
    [InlineData(1.23e-10d, "0.000000000123")]
    [InlineData(1e20d, "100000000000000000000")]
    public void GetDecimal_Double_RoundsTo15SignificantDigits(double input, string expectedText)
    {
        using var reader = CreateSingleValueReader(input);
        var expected = decimal.Parse(expectedText, CultureInfo.InvariantCulture);

        var actual = reader.GetDecimal(0);

        Assert.Equal(expected, actual);
        Assert.Equal(expected.ToString(CultureInfo.InvariantCulture), actual.ToString(CultureInfo.InvariantCulture));
    }

    [Fact]
    public void GetDecimal_NegativeZeroAndUnderflow_ReturnsZero()
    {
        using var negZeroReader = CreateSingleValueReader(-0.0d);
        Assert.Equal(0m, negZeroReader.GetDecimal(0));

        using var underflowReader = CreateSingleValueReader(1e-29d);
        Assert.Equal(0m, underflowReader.GetDecimal(0));
    }

    [Theory]
    [InlineData(13.33f, "13.33")]
    [InlineData(1.23f, "1.23")]
    [InlineData(-0.5f, "-0.5")]
    public void GetDecimal_Float_RoundsTo7SignificantDigits(float input, string expectedText)
    {
        using var reader = CreateSingleValueReader(input);
        var expected = decimal.Parse(expectedText, CultureInfo.InvariantCulture);

        var actual = reader.GetDecimal(0);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("13.33", "13.33")]
    [InlineData("12345678901234567890.12345678", "12345678901234567890.12345678")]
    public void GetDecimal_String_ParsesInvariant(string input, string expectedText)
    {
        using var reader = CreateSingleValueReader(input);
        var expected = decimal.Parse(expectedText, CultureInfo.InvariantCulture);

        Assert.Equal(expected, reader.GetDecimal(0));
    }

    [Fact]
    public void GetDecimal_IntegerAndDecimal_PreservesValue()
    {
        using var longReader = CreateSingleValueReader(42L);
        Assert.Equal(42m, longReader.GetDecimal(0));

        using var decReader = CreateSingleValueReader(13.3300m);
        Assert.Equal(13.3300m, decReader.GetDecimal(0));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(double.MaxValue)]
    public void GetDecimal_NonFiniteOrOutOfRangeDouble_ThrowsOverflowException(double input)
    {
        using var reader = CreateSingleValueReader(input);

        Assert.Throws<OverflowException>(() => reader.GetDecimal(0));
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void GetDecimal_NonFiniteFloat_ThrowsOverflowException(float input)
    {
        using var reader = CreateSingleValueReader(input);

        Assert.Throws<OverflowException>(() => reader.GetDecimal(0));
    }

    [Fact]
    public void GetDecimal_CommaDecimalCulture_UsesInvariantParsing()
    {
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

            using var doubleReader = CreateSingleValueReader(13.33d);
            Assert.Equal(13.33m, doubleReader.GetDecimal(0));

            using var stringReader = CreateSingleValueReader("13.33");
            Assert.Equal(13.33m, stringReader.GetDecimal(0));
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }
}
