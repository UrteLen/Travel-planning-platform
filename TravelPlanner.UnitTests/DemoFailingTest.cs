using Xunit;

public class DemoFailingTest
{
    [Fact]
    public void Gate_demo_fails_on_purpose()
    {
        Assert.True(false);
    }
}