namespace TestRunner.Abstractions.Hub;

public abstract record TestTreeNode(string Name, string SourcePath)
{
    public sealed record Package(string Name, string SourcePath, IReadOnlyList<TestTreeNode> Children)
        : TestTreeNode(Name, SourcePath);

    public sealed record Test(string Name, string SourcePath, TestScriptInfo Script)
        : TestTreeNode(Name, SourcePath);
}
