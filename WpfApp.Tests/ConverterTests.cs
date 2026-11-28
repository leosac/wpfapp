using Leosac.WpfApp.Domain;
using System.Globalization;
using System.Windows.Data;

namespace WpfApp.Tests;

[TestClass]
public sealed class ConverterTests
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    [TestMethod]
    public void ByteArrayToStringConverter_ConvertsBytesToUppercaseHex()
    {
        var converter = new ByteArrayToStringConverter();

        var result = converter.Convert(new byte[] { 0x00, 0xAB, 0xFF }, typeof(string), null!, Culture);

        Assert.AreEqual("00ABFF", result);
    }

    [TestMethod]
    public void ByteArrayToStringConverter_ReturnsDoNothingForUnsupportedValues()
    {
        var converter = new ByteArrayToStringConverter();

        Assert.AreSame(Binding.DoNothing, converter.Convert(null!, typeof(string), null!, Culture));
        Assert.AreSame(Binding.DoNothing, converter.Convert("text", typeof(string), null!, Culture));
    }

    [TestMethod]
    public void ByteArrayToStringConverter_ParsesHexAndRejectsInvalidInput()
    {
        var converter = new ByteArrayToStringConverter();

        CollectionAssert.AreEqual(new byte[] { 0x00, 0xAB, 0xFF },
            (byte[])converter.ConvertBack("00ABFF", typeof(byte[]), null!, Culture));
        Assert.AreSame(Binding.DoNothing, converter.ConvertBack("xyz", typeof(byte[]), null!, Culture));
        Assert.AreSame(Binding.DoNothing, converter.ConvertBack(null!, typeof(byte[]), null!, Culture));
        Assert.AreSame(Binding.DoNothing, converter.ConvertBack(123, typeof(byte[]), null!, Culture));
    }

    [TestMethod]
    public void ByteLengthToCharLengthConverter_DoublesAndHalvesLength()
    {
        var converter = new ByteLengthToCharLengthConverter();

        Assert.AreEqual(10u, converter.Convert(5, typeof(uint), null!, Culture));
        Assert.AreEqual(5u, converter.ConvertBack(11, typeof(uint), null!, Culture));
    }

    [TestMethod]
    public void ByteLengthToCharLengthConverter_ReturnsDoNothingForNull()
    {
        var converter = new ByteLengthToCharLengthConverter();

        Assert.AreSame(Binding.DoNothing, converter.Convert(null!, typeof(uint), null!, Culture));
        Assert.AreSame(Binding.DoNothing, converter.ConvertBack(null!, typeof(uint), null!, Culture));
    }
}
