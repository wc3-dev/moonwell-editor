using System.Buffers.Binary;
using System.Text;

namespace MoonwellEditor.Session.Tests;

/// <summary>Finding file paths with non-ASCII letters in texts and models.</summary>
public sealed class FileNamesInTests
{
    [Fact]
    public void Non_ascii_names_in_text_are_kept()
    {
        var names = FileNamesIn.Text("call Preload(\"war3mapImported\\\\Заметки\\\\Ångström.blp\")");
        Assert.Contains(@"war3mapImported\Заметки\Ångström.blp", names);
    }

    [Fact]
    public void Non_ascii_names_in_bytes_decode_utf8_and_fall_back_to_latin1()
    {
        var utf8 = Encoding.UTF8.GetBytes("\"war3mapImported\\Ångström.mdx\"");
        Assert.Contains(@"war3mapImported\Ångström.mdx", FileNamesIn.Bytes(utf8));

        var latin1 = Encoding.Latin1.GetBytes("\"war3mapImported\\Épée.blp\"");
        Assert.Contains(@"war3mapImported\Épée.blp", FileNamesIn.Bytes(latin1));
    }

    [Fact]
    public void Model_attachment_paths_keep_non_ascii_names()
    {
        var pathBytes = Encoding.UTF8.GetBytes(@"war3mapImported\Äx.mdx");
        var commonSize = 4;
        var entry = new byte[4 + commonSize + 260];
        BinaryPrimitives.WriteUInt32LittleEndian(entry, (uint)entry.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(entry.AsSpan(4), (uint)commonSize);
        pathBytes.CopyTo(entry.AsSpan(4 + commonSize));

        var mdx = new byte[4 + 8 + entry.Length];
        "MDLX"u8.CopyTo(mdx);
        "ATCH"u8.CopyTo(mdx.AsSpan(4));
        BinaryPrimitives.WriteUInt32LittleEndian(mdx.AsSpan(8), (uint)entry.Length);
        entry.CopyTo(mdx.AsSpan(12));

        Assert.Contains(@"war3mapImported\Äx.mdx", FileNamesIn.Bytes(mdx));
    }

    [Fact]
    public void Byte_order_marks_and_non_ascii_words_before_a_path_do_not_hide_it()
    {
        byte[] toc = [0xEF, 0xBB, 0xBF, .. "war3mapImported\\ui.fdf\r\n"u8];
        Assert.Contains(@"war3mapImported\ui.fdf", FileNamesIn.Bytes(toc));

        Assert.Contains(@"war3mapImported\x.blp", FileNamesIn.Text("// 图标：war3mapImported\\x.blp"));
    }
}
