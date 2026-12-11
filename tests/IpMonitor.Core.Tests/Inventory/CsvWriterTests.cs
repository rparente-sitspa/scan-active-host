using System.Text;
using IpMonitor.Core.Inventory;

namespace IpMonitor.Core.Tests.Inventory;

public class CsvWriterTests
{
    private static string Testo(byte[] csv) => Encoding.UTF8.GetString(csv, 3, csv.Length - 3);

    [Fact]
    public void Scrive_utf8_con_bom_punto_e_virgola_e_crlf()
    {
        var csv = CsvWriter.Write(["Indirizzo", "Città"], [["10.100.2.1", "Forlì"], ["10.100.2.2", ""]]);

        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, csv[..3]);
        Assert.Equal("Indirizzo;Città\r\n10.100.2.1;Forlì\r\n10.100.2.2;\r\n", Testo(csv));
    }

    [Theory]
    [InlineData("pc-015.sit.local", "pc-015.sit.local")]
    [InlineData("a;b", "\"a;b\"")]
    [InlineData("disse \"ciao\"", "\"disse \"\"ciao\"\"\"")]
    [InlineData("riga\nnuova", "\"riga\nnuova\"")]
    public void Mette_le_virgolette_solo_dove_servono(string valore, string atteso) =>
        Assert.Equal(atteso, CsvWriter.Escape(valore));

    [Theory]
    [InlineData("=cmd.sit.local", "'=cmd.sit.local")]
    [InlineData("+39", "'+39")]
    [InlineData("-1", "'-1")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    [InlineData("\tx", "'\tx")]
    [InlineData("\rx", "\"'\rx\"")]
    public void Neutralizza_i_valori_che_sembrano_formule(string valore, string atteso) =>
        Assert.Equal(atteso, CsvWriter.Escape(valore));
}
