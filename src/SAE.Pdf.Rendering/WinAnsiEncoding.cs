namespace SAE.Pdf.Rendering;

/// <summary>Mapeo de caracteres Unicode a bytes WinAnsiEncoding.</summary>
public static class WinAnsiEncoding
{
    private static readonly Dictionary<char, byte> ExtraMap = new()
    {
        ['€'] = 0x80,
        ['‚'] = 0x82,
        ['ƒ'] = 0x83,
        ['„'] = 0x84,
        ['…'] = 0x85,
        ['†'] = 0x86,
        ['‡'] = 0x87,
        ['ˆ'] = 0x88,
        ['‰'] = 0x89,
        ['Š'] = 0x8A,
        ['‹'] = 0x8B,
        ['Œ'] = 0x8C,
        ['Ž'] = 0x8E,
        ['‘'] = 0x91,
        ['’'] = 0x92,
        ['“'] = 0x93,
        ['”'] = 0x94,
        ['•'] = 0x95,
        ['–'] = 0x96,
        ['—'] = 0x97,
        ['˜'] = 0x98,
        ['™'] = 0x99,
        ['š'] = 0x9A,
        ['›'] = 0x9B,
        ['œ'] = 0x9C,
        ['ž'] = 0x9E,
        ['Ÿ'] = 0x9F,
    };

    public static byte Encode(char c)
    {
        if (c < 256)
            return c == 0xAD ? (byte)'-' : (byte)c;

        return ExtraMap.TryGetValue(c, out var mapped) ? mapped : (byte)'?';
    }

    public static string Escape(byte[] encoded)
    {
        var sb = new System.Text.StringBuilder(encoded.Length + 8);
        foreach (var b in encoded)
        {
            switch (b)
            {
                case (byte)'(': sb.Append("\\("); break;
                case (byte)')': sb.Append("\\)"); break;
                case (byte)'\\': sb.Append("\\\\"); break;
                default: sb.Append((char)b); break;
            }
        }
        return sb.ToString();
    }

    public static string EncodeAndEscape(string text)
    {
        var bytes = new byte[text.Length];
        for (int i = 0; i < text.Length; i++)
            bytes[i] = Encode(text[i]);
        return Escape(bytes);
    }
}
