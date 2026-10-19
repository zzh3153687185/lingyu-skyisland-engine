using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Initialize;
using AuraEngine.Utilities;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using System.Reflection;
using System.Text.Json;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI"), DoNotParallelize]
public sealed class LoadingReliabilityTests
{
    private string _root = null!;

    [TestInitialize]
    public void Setup()
    {
        _root = Path.Combine(Path.GetTempPath(), "AuraLoading-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        File.WriteAllText(Path.Combine(_root, "test.fx"), "shader source");
    }

    [TestCleanup]
    public void Cleanup()
    {
        // This GUID-owned directory is created by this test and never contains links.
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    [TestMethod]
    public void MatchingPrecompiledCacheRequiresNoGraphicsDeviceOrCompiler()
    {
        (string bytecode, string metadata) = CreateCache(LoadingUtil.ShaderCompilerIdentity);
        Assert.IsTrue(LoadingUtil.IsShaderCacheValid(_root, bytecode, metadata));
    }

    [TestMethod]
    public void SourceAndIncludeChangesInvalidateCache()
    {
        (string bytecode, string metadata) = CreateCache(LoadingUtil.ShaderCompilerIdentity);
        File.WriteAllText(Path.Combine(_root, "shared.fxh"), "dependency");
        Assert.IsFalse(LoadingUtil.IsShaderCacheValid(_root, bytecode, metadata));
        File.Delete(Path.Combine(_root, "shared.fxh"));
        File.WriteAllText(Path.Combine(_root, "test.fx"), "changed source");
        Assert.IsFalse(LoadingUtil.IsShaderCacheValid(_root, bytecode, metadata));
    }

    [TestMethod]
    public void ChangedBytecodeWrongCompilerAndCorruptMetadataAreRejected()
    {
        (string bytecode, string metadata) = CreateCache(LoadingUtil.ShaderCompilerIdentity);
        File.AppendAllText(bytecode, "tampered");
        Assert.IsFalse(LoadingUtil.IsShaderCacheValid(_root, bytecode, metadata));
        CreateCache("unreviewed-global-compiler");
        Assert.IsFalse(LoadingUtil.IsShaderCacheValid(_root, bytecode, metadata));
        File.WriteAllText(metadata, "broken");
        Assert.IsFalse(LoadingUtil.IsShaderCacheValid(_root, bytecode, metadata));
    }

    [TestMethod]
    public void MissingRequiredAssetRestoresContentRootAndRetainsSourceContext()
    {
        using ContentManager content = new(new GameServiceContainer(), "unchanged-root");
        MethodInfo load = typeof(SharedAssets).GetMethod("LoadIn", BindingFlags.NonPublic | BindingFlags.Static)!;
        TargetInvocationException wrapper = Assert.ThrowsException<TargetInvocationException>(() => load.Invoke(null, [_root, content, typeof(SharedAssets.Shaders), true, true]));
        Assert.AreEqual("unchanged-root", content.RootDirectory);
        Assert.IsInstanceOfType<ResourceFaultException>(wrapper.InnerException);
        Assert.IsInstanceOfType<ContentLoadException>(wrapper.InnerException!.InnerException);
        StringAssert.Contains(wrapper.InnerException.ToString(), _root);
        StringAssert.Contains(wrapper.InnerException.ToString(), nameof(SharedAssets.Shaders));
    }

    [TestMethod]
    public void InitializerFailureKeepsOriginalExceptionAndStopsTheDependencyChain()
    {
        Type helper = typeof(GameStates).GetNestedType("InitializeHelper", BindingFlags.NonPublic)!;
        MethodInfo initialize = helper.GetMethod("CallInitializeMethods", BindingFlags.Public | BindingFlags.Static)!;
        TargetInvocationException wrapper = Assert.ThrowsException<TargetInvocationException>(() => initialize.Invoke(null, [new[] { typeof(LoadingReliabilityTests).Assembly }]));
        Assert.IsInstanceOfType<ResourceFaultException>(wrapper.InnerException);
        Assert.IsInstanceOfType<ContentLoadException>(wrapper.InnerException!.InnerException);
        StringAssert.Contains(wrapper.InnerException.ToString(), "required-test-asset.fx");
        StringAssert.Contains(wrapper.InnerException.ToString(), nameof(FailingInitializer));
    }

    private (string Bytecode, string Metadata) CreateCache(string compiler)
    {
        string compiled = Path.Combine(_root, "Compiled");
        Directory.CreateDirectory(compiled);
        string bytecode = Path.Combine(compiled, "test.mgfxo"), metadata = bytecode + ".json";
        File.WriteAllBytes(bytecode, [1, 2, 3, 4]);
        LoadingUtil.ShaderCacheInfo info = new(1, compiler, "test.fx", LoadingUtil.GetShaderSourceFingerprint(_root), LoadingUtil.GetFileHash(bytecode));
        File.WriteAllText(metadata, JsonSerializer.Serialize(info));
        return (bytecode, metadata);
    }

    private static class FailingInitializer
    {
        [GameInitializer(0)]
        public static void Fail() => throw new ContentLoadException("required-test-asset.fx");
    }
}
