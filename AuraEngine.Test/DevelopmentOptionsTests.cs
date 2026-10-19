using AuraEngine.Development;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuraEngine.Test;

[TestClass]
[TestCategory("CI")]
public sealed class DevelopmentOptionsTests
{
    [TestMethod]
    public void PlayerLaunchDoesNotRequireOrCreateADeveloperSession()
    {
        DevelopmentOptions options = DevelopmentOptions.Parse([]);
        Assert.IsFalse(options.Enabled);
        Assert.IsNull(options.SessionDirectory);
        Assert.IsNull(options.ContentMode);
    }

    [TestMethod]
    public void PlayerContentModeIsIndependentFromDeveloperOptions()
    {
        DevelopmentOptions options = DevelopmentOptions.Parse(["--content-mode", "dawn"]);
        Assert.IsFalse(options.Enabled);
        Assert.IsNull(options.SessionDirectory);
        Assert.AreEqual("dawn", options.ContentMode);
    }

    [TestMethod]
    public void DeveloperLaunchNormalizesAbsoluteSessionAndAcceptsRegisteredNodeSyntax()
    {
        string session = Path.Combine(Path.GetTempPath(), "AuraEngine-tests", Guid.NewGuid().ToString("N"));
        DevelopmentOptions options = DevelopmentOptions.Parse(["--development", "--dev-session", session, "--dev-node", "dawn.cave", "--dev-version", "dawn-preview"]);
        Assert.IsTrue(options.Enabled);
        Assert.AreEqual(Path.GetFullPath(session), options.SessionDirectory);
        Assert.AreEqual("dawn.cave", options.NodeId);
        Assert.AreEqual("dawn-preview", options.VersionId);
        Assert.IsFalse(Directory.Exists(session), "Parsing must not create session files or directories.");
    }

    [TestMethod]
    [DataRow("--dev-node")]
    [DataRow("--dev-session")]
    [DataRow("--dev-version")]
    public void DeveloperArgumentsRequireExplicitOptIn(string argument)
        => Assert.ThrowsException<ArgumentException>(() => DevelopmentOptions.Parse([argument, "value"]));

    [TestMethod]
    public void RelativeAndFilesystemRootSessionPathsAreRejected()
    {
        Assert.ThrowsException<ArgumentException>(() => DevelopmentOptions.Parse(["--development", "--dev-session", "relative-session"]));
        Assert.ThrowsException<ArgumentException>(() => DevelopmentOptions.Parse(["--development", "--dev-session", Path.GetPathRoot(Path.GetTempPath())!]));
    }

    [TestMethod]
    public void UnknownDuplicateAndMissingArgumentsAreRejected()
    {
        Assert.ThrowsException<ArgumentException>(() => DevelopmentOptions.Parse(["--unknown"]));
        Assert.ThrowsException<ArgumentException>(() => DevelopmentOptions.Parse(["--development", "--development"]));
        Assert.ThrowsException<ArgumentException>(() => DevelopmentOptions.Parse(["--content-mode", "dawn", "--content-mode", "dawn"]));
        Assert.ThrowsException<ArgumentException>(() => DevelopmentOptions.Parse(["--dev-node"]));
    }

    [TestMethod]
    [DataRow("../outside")]
    [DataRow("dawn/cave")]
    [DataRow("dawn\\cave")]
    [DataRow("dawn..cave")]
    [DataRow(".dawn")]
    [DataRow("dawn.")]
    [DataRow("晨岛")]
    public void NodeNamesCannotBecomePathsOrContainEmptySegments(string node)
    {
        string session = Path.Combine(Path.GetTempPath(), "AuraEngine-tests", Guid.NewGuid().ToString("N"));
        Assert.ThrowsException<ArgumentException>(() => DevelopmentOptions.Parse(["--development", "--dev-session", session, "--dev-node", node]));
    }

    [TestMethod]
    public void VersionAndContentModeCannotContainNodeSeparators()
    {
        string session = Path.Combine(Path.GetTempPath(), "AuraEngine-tests", Guid.NewGuid().ToString("N"));
        Assert.ThrowsException<ArgumentException>(() => DevelopmentOptions.Parse(["--development", "--dev-session", session, "--dev-version", "dawn.preview"]));
        Assert.ThrowsException<ArgumentException>(() => DevelopmentOptions.Parse(["--content-mode", "dawn.preview"]));
    }
}
