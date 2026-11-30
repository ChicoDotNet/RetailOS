using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// Inspect handwritten declarations (including public test methods and interface methods).
// Primary constructors on records and synthesized members are not explicit methods.
if (args.Length != 1) { Console.Error.WriteLine("Usage: XmlDocs <repository-root>"); return 2; }
var root = Path.GetFullPath(args[0]);
var options = new CSharpParseOptions(LanguageVersion.Latest, DocumentationMode.Diagnose);
var failures = 0;
var checkedMembers = 0;
foreach (var directory in new[] { "src", "tests", "tools" })
{
    foreach (var file in Directory.EnumerateFiles(Path.Combine(root, directory), "*.cs", SearchOption.AllDirectories))
    {
        var relative = Path.GetRelativePath(root, file);
        if (relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(x => x is "bin" or "obj") || file.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)) continue;
        var syntax = CSharpSyntaxTree.ParseText(File.ReadAllText(file), options, file);
        foreach (var method in syntax.GetRoot().DescendantNodes().OfType<BaseMethodDeclarationSyntax>())
        {
            if (!method.Modifiers.Any(SyntaxKind.PublicKeyword) &&
                !(method.Parent is InterfaceDeclarationSyntax && !method.Modifiers.Any(SyntaxKind.PrivateKeyword))) continue;
            checkedMembers++;
            var documented = method.GetLeadingTrivia().Select(x => x.GetStructure()).OfType<DocumentationCommentTriviaSyntax>()
                .SelectMany(x => x.Content).Any(x =>
                    x is XmlElementSyntax element && element.StartTag.Name.LocalName.ValueText == "summary" &&
                    !string.IsNullOrWhiteSpace(string.Concat(element.Content.Select(t => t.ToString())).Replace("///", "")) ||
                    x is XmlEmptyElementSyntax empty && empty.Name.LocalName.ValueText == "inheritdoc");
            if (documented) continue;
            failures++;
            Console.Error.WriteLine($"{relative}:{method.GetLocation().GetLineSpan().StartLinePosition.Line + 1}: missing XML summary/inheritdoc");
        }
    }
}
Console.WriteLine($"XML documentation: {checkedMembers - failures}/{checkedMembers} explicit public methods documented.");
return failures == 0 ? 0 : 1;
