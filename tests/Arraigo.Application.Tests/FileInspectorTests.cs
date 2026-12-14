using Arraigo.Application.Documents;

using FluentAssertions;

namespace Arraigo.Application.Tests;

public class FileInspectorTests
{
    [Fact]
    public void Detects_pdf_png_and_jpeg_by_magic_bytes()
    {
        FileInspector.DetectMime("%PDF-1.7 ..."u8).Should().Be("application/pdf");
        FileInspector.DetectMime([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00]).Should().Be("image/png");
        FileInspector.DetectMime([0xFF, 0xD8, 0xFF, 0xE0]).Should().Be("image/jpeg");
    }

    [Fact]
    public void Rejects_other_content_even_if_named_pdf() =>
        FileInspector.DetectMime("MZ\x90\0 executable"u8).Should().BeNull();

    [Theory]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData(@"C:\Users\x\constancia ARCA.pdf", "constancia ARCA.pdf")]
    [InlineData("f931<script>.pdf", "f931_script_.pdf")]
    [InlineData("", "documento")]
    public void Sanitizes_file_names(string input, string expected) =>
        FileInspector.SanitizeFileName(input).Should().Be(expected);
}
