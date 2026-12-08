using NUnit.Framework;

/// <summary>
/// Temporary check that the EditMode test assembly compiles and runs.
/// Delete this file once the first real AC test exists.
/// </summary>
public class SetupSmokeTests
{
    [Test]
    public void TestRunner_WhenRunAll_ThenThisTestPasses()
    {
        // Arrange
        int expected = 2;

        // Act
        int actual = 1 + 1;

        // Assert
        Assert.AreEqual(expected, actual);
    }
}
