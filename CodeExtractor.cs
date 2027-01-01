using System.Text.RegularExpressions;

namespace PhantomMotion;

public sealed record CodeBlock(string Language, string Code);

public static class CodeExtractor
{
    public static List<CodeBlock> Extract(string text)
    {
        var blocks = new List<CodeBlock>();
        foreach (Match match in Regex.Matches(text, @"```(?<lang>[^\r\n]*)\r?\n(?<code>.*?)```", RegexOptions.Singleline))
        {
            blocks.Add(new CodeBlock(match.Groups["lang"].Value.Trim(), match.Groups["code"].Value.TrimEnd()));
        }
        return blocks;
    }

    public static string SmokeTest()
    {
        string text = "Here is code:\n```csharp\nvar x = 1;\n```\nAnd more:\n```python\nprint(1)\n```";
        var blocks = Extract(text);
        return blocks.Count == 2 && blocks[0].Language == "csharp" && blocks[1].Code == "print(1)"
            ? "PASS: fenced code blocks extract correctly."
            : "FAIL: code extraction failed.";
    }
}
