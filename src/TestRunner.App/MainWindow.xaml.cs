using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using TestRunner.Abstractions;
using TestRunner.Abstractions.Hub;
using TestRunner.Core;
using TestRunner.Core.Modules;

namespace TestRunner.App;

public partial class MainWindow : Window
{
    private readonly ITestHub _testHub;
    private TestTreeNode? _rootNode;
    private bool _isRunning;

    public MainWindow()
    {
        InitializeComponent();
        _testHub = new TestHub([
            new ApiTestExecutorModule(),
            new UiTestExecutorModule(),
            new StubTestExecutorModule()
        ]);

        InputBindings.Add(new KeyBinding(new RelayCommand(_ => BrowseRoot_Click(this, new RoutedEventArgs())), Key.O, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(new RelayCommand(_ => LoadTree_Click(this, new RoutedEventArgs())), Key.F5, ModifierKeys.None));
        InputBindings.Add(new KeyBinding(new RelayCommand(_ => RunSelected_Click(this, new RoutedEventArgs())), Key.F6, ModifierKeys.None));
    }

    private async void LoadTree_Click(object sender, RoutedEventArgs e)
    {
        var rootPath = RootPathTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            SetStatus("Specify path to root ITD file.");
            return;
        }

        if (!File.Exists(rootPath))
        {
            SetStatus("ITD file not found.");
            return;
        }

        try
        {
            SetBusyState(true, "Loading...");
            _rootNode = await _testHub.LoadTreeAsync(rootPath);
            TestsTreeView.Items.Clear();
            TestsTreeView.Items.Add(CreateTreeItem(_rootNode));
            UpdateSelectionCommands(null);
            SetStatus($"Loaded {Path.GetFileName(rootPath)}");
            AppendOutput($"Loaded tree from {rootPath}{Environment.NewLine}");
        }
        catch (Exception ex)
        {
            SetStatus("Load failed.");
            AppendOutput(ex + Environment.NewLine);
            MessageBox.Show(this, ex.Message, "Load error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            SetBusyState(false, StatusTextBlock.Text);
        }
    }

    private void BrowseRoot_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "ITD XML (*.itd.xml)|*.itd.xml|XML (*.xml)|*.xml|All files (*.*)|*.*",
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) == true)
        {
            RootPathTextBox.Text = dialog.FileName;
            LoadTree_Click(sender, e);
        }
    }

    private void TestsTreeView_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (TestsTreeView.SelectedItem is not TreeViewItem item || item.Tag is not TestTreeNode node)
        {
            DetailsTextBlock.Text = string.Empty;
            UpdateSelectionCommands(null);
            return;
        }

        DetailsTextBlock.Text = BuildDetails(node);
        UpdateSelectionCommands(node);
    }

    private void TestsTreeView_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_isRunning)
        {
            return;
        }

        if (TestsTreeView.SelectedItem is TreeViewItem item && item.Tag is TestTreeNode.Test)
        {
            RunSelected_Click(sender, e);
        }
    }

    private async void RunSelected_Click(object sender, RoutedEventArgs e)
    {
        if (TestsTreeView.SelectedItem is not TreeViewItem item || item.Tag is not TestTreeNode.Test testNode)
        {
            SetStatus("Select a test node.");
            return;
        }

        await RunTestsAsync([testNode], testNode.Name);
    }

    private async void RunPackage_Click(object sender, RoutedEventArgs e)
    {
        if (TestsTreeView.SelectedItem is not TreeViewItem item)
        {
            SetStatus("Select a package node.");
            return;
        }

        if (item.Tag is not TestTreeNode.Package package)
        {
            SetStatus("Select a package node.");
            return;
        }

        var tests = CollectTests(package).ToArray();
        if (tests.Length == 0)
        {
            SetStatus("Package has no tests.");
            return;
        }

        await RunTestsAsync(tests, package.Name);
    }

    private async Task RunTestsAsync(IReadOnlyList<TestTreeNode.Test> tests, string scopeName)
    {
        if (_isRunning)
        {
            return;
        }

        SetBusyState(true, "Running...");
        var passed = 0;
        var failed = 0;

        try
        {
            AppendOutput($"=== Run {scopeName} ({tests.Count} test(s)) ==={Environment.NewLine}");

            foreach (var testNode in tests)
            {
                AppendOutput($"--- {testNode.Name} ---{Environment.NewLine}");
                SetStatus($"Running {testNode.Name}...");

                var reporter = new UiTestRunReporter(line => AppendOutput(line + Environment.NewLine));
                var result = await _testHub.RunTestAsync(testNode.Script, reporter);

                AppendOutput($"Result: {result.Status} ({result.Duration.TotalSeconds:F2}s){Environment.NewLine}");
                AppendOutput(result.Message + Environment.NewLine);

                if (result.Status == TestRunStatus.Passed)
                {
                    passed++;
                }
                else
                {
                    failed++;
                }
            }

            SetStatus(failed == 0
                ? $"Done: {passed} passed"
                : $"Done: {passed} passed, {failed} failed");
        }
        finally
        {
            SetBusyState(false, StatusTextBlock.Text);
        }
    }

    private void ExpandAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in TestsTreeView.Items.OfType<TreeViewItem>())
        {
            SetExpandedState(item, true);
        }
    }

    private void CollapseAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in TestsTreeView.Items.OfType<TreeViewItem>())
        {
            SetExpandedState(item, false);
        }
    }

    private void ClearOutput_Click(object sender, RoutedEventArgs e)
    {
        OutputTextBox.Clear();
    }

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void UpdateSelectionCommands(TestTreeNode? node)
    {
        var isTest = node is TestTreeNode.Test;
        var isPackage = node is TestTreeNode.Package package && CollectTests(package).Any();

        RunButton.IsEnabled = !_isRunning && isTest;
        RunPackageButton.IsEnabled = !_isRunning && isPackage;
        RunSelectedMenuItem.IsEnabled = !_isRunning && isTest;
        RunPackageMenuItem.IsEnabled = !_isRunning && isPackage;
    }

    private void SetBusyState(bool isBusy, string status)
    {
        _isRunning = isBusy;
        SetStatus(status);
        UpdateSelectionCommands(GetSelectedNode());
    }

    private TestTreeNode? GetSelectedNode()
    {
        return TestsTreeView.SelectedItem is TreeViewItem item ? item.Tag as TestTreeNode : null;
    }

    private static IEnumerable<TestTreeNode.Test> CollectTests(TestTreeNode.Package package)
    {
        foreach (var child in package.Children)
        {
            switch (child)
            {
                case TestTreeNode.Test test:
                    yield return test;
                    break;
                case TestTreeNode.Package nestedPackage:
                    foreach (var nestedTest in CollectTests(nestedPackage))
                    {
                        yield return nestedTest;
                    }

                    break;
            }
        }
    }

    private static void SetExpandedState(TreeViewItem item, bool isExpanded)
    {
        item.IsExpanded = isExpanded;
        foreach (var child in item.Items.OfType<TreeViewItem>())
        {
            SetExpandedState(child, isExpanded);
        }
    }

    private static TreeViewItem CreateTreeItem(TestTreeNode node)
    {
        var item = new TreeViewItem
        {
            Header = CreateHeader(node),
            Tag = node,
            IsExpanded = true
        };

        if (node is TestTreeNode.Package package)
        {
            foreach (var child in package.Children)
            {
                item.Items.Add(CreateTreeItem(child));
            }
        }

        return item;
    }

    private static StackPanel CreateHeader(TestTreeNode node)
    {
        var icon = node is TestTreeNode.Test ? "▸" : "▾";
        var name = new TextBlock
        {
            Text = node.Name,
            VerticalAlignment = VerticalAlignment.Center
        };

        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                new TextBlock
                {
                    Text = icon,
                    Margin = new Thickness(0, 0, 6, 0),
                    Foreground = System.Windows.Media.Brushes.Gray,
                    VerticalAlignment = VerticalAlignment.Center
                },
                name
            }
        };
    }

    private static string BuildDetails(TestTreeNode node)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"Name: {node.Name}");
        builder.AppendLine($"Source: {node.SourcePath}");

        if (node is TestTreeNode.Package package)
        {
            var testCount = CollectTests(package).Count();
            builder.AppendLine("Type: package");
            builder.AppendLine($"Tests: {testCount}");
            return builder.ToString();
        }

        if (node is not TestTreeNode.Test test)
        {
            return builder.ToString();
        }

        builder.AppendLine("Type: test");
        builder.AppendLine($"Directory: {test.Script.TestDirectory}");
        builder.AppendLine($"Steps: {test.Script.Steps.Count}");
        builder.AppendLine();
        builder.AppendLine("Parameters:");

        foreach (var pair in test.Script.Parameters.OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase))
        {
            builder.AppendLine($"  {pair.Key} = {pair.Value}");
        }

        builder.AppendLine();
        builder.AppendLine("Steps:");
        foreach (var step in test.Script.Steps)
        {
            builder.AppendLine($"  - {step.Kind}");
        }

        return builder.ToString();
    }

    private void AppendOutput(string text)
    {
        OutputTextBox.AppendText(text);
        OutputTextBox.ScrollToEnd();
    }

    private void SetStatus(string text)
    {
        StatusTextBlock.Text = text;
    }

    private sealed class UiTestRunReporter(Action<string> writeLine) : ITestRunReporter
    {
        public void WriteLine(string message) => writeLine(message);
    }

    private sealed class RelayCommand(Action<object?> execute) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => execute(parameter);
    }
}
