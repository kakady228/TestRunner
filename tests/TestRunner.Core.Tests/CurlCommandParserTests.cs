using TestRunner.Core.Execution;

namespace TestRunner.Core.Tests;

public class CurlCommandParserTests
{
    [Fact]
    public void Parse_extracts_url_from_curl_test_command()
    {
        var request = CurlCommandParser.Parse(
            @"C:\tools\curl-test.bat ""--url=http://retp.test/api?action=etp&token=1""",
            Environment.CurrentDirectory);

        Assert.Equal("http://retp.test/api?action=etp&token=1", request.Url);
    }
}
