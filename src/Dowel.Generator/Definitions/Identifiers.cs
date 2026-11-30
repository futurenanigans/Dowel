using Microsoft.CodeAnalysis.CSharp;

namespace Dowel.Generator.Definitions;

// Writes a name read from a symbol as an identifier in generated code. A symbol's name carries no @, so a name that is
// a C# keyword gets one. A name written into a string literal, such as a message or a property name VerifyModel
// compares, does not go through here.
internal static class Identifiers
{
    private const string Verbatim = "@";

    // A contextual keyword is escaped as a reserved one is: await is a keyword in the async methods that write a
    // column or call the context, and the compiler reports a class declared as record without the @.
    // test: {"project":"../../tests/Dowel.Tests/Dowel.Tests.csproj","framework":"net10.0","member":"M:Dowel.Tests.RepositoryGeneratorTests.ContextualKeywordNamesAreEscapedWhereTheGeneratedCodeWouldReadThemAsKeywords"}
    public static string Escape(string name)
    {
        bool isKeyword = SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None || SyntaxFacts.GetContextualKeywordKind(name) != SyntaxKind.None;
        return isKeyword ? Verbatim + name : name;
    }
}
