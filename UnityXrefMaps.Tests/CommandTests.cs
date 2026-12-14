using System.CommandLine;
using System.Globalization;
using Meziantou.Extensions.Logging.Xunit.v3;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using UnityXrefMaps.Commands;

namespace UnityXrefMaps.Tests;

public class CommandTests(ITestOutputHelper output) : IAsyncLifetime, IAsyncDisposable
{
    /// <summary>
    /// docs.unity3d.com rate-limits GitHub runners longer than the default attempts cover (1+2+4+8 s of
    /// backoff); 8 attempts wait up to 1+2+4+8+16+32+60 s per link.
    /// </summary>
    private const int TestMaxAttempts = 8;

    // DocFX resolves the paths of its configuration file relative to this file: keep them next to it.
    private const string RepositoryDirectoryName = "repository";
    private const string DocFxFilterFileName = "filter_config.yml";

    private readonly string _workingDirectoryPath = TestRepository.NewTempPath();
    private string RepositoryDirectoryPath => Path.Combine(_workingDirectoryPath, RepositoryDirectoryName);
    private string XrefDirectoryPath => Path.Combine(_workingDirectoryPath, "xref");
    private string DocFxFilePath => Path.Combine(_workingDirectoryPath, "config.json");
    private string DocFxFilterFilePath => Path.Combine(_workingDirectoryPath, DocFxFilterFileName);

    private sealed class CustomStringWriter(ILogger logger, LogLevel logLevel) : StringWriter
    {
        public override void Write(string? value)
        {
            base.Write(value);

            if (logger.IsEnabled(logLevel))
            {
                logger.Log(logLevel, "{Message}", value);
            }
        }
    }

    [Fact]
    public async Task UnityEditor_BuildTest_Success()
    {
        string docFxFileContent = await File.ReadAllTextAsync("docfx.json", TestContext.Current.CancellationToken);

        docFxFileContent = docFxFileContent.Replace("UnityCsReference/", RepositoryDirectoryName + '/');
        docFxFileContent = docFxFileContent.Replace("filterConfig.yml", DocFxFilterFileName);

        await File.WriteAllTextAsync(DocFxFilePath, docFxFileContent, TestContext.Current.CancellationToken);

        string docFxFilterConfigContent = """
### YamlMime:ManagedReference
---
apiRules:
  - include:
      uidRegex: ^UnityEngine\.Vector2$
  - include:
      uidRegex: ^UnityEngine\.Vector3$
  - include:
      uidRegex: ^UnityEngine\.Vector3\.Lerp\(
  - include:
      uidRegex: ^UnityEngine\.Vector3\.#ctor
  - include:
      uidRegex: ^UnityEngine\.Vector3\.op_Addition\(
  - include:
      uidRegex: ^UnityEngine\.Vector3\.zero$
  - include:
      uidRegex: ^UnityEngine\.Pool\.ObjectPool`1$
  - include:
      uidRegex: ^UnityEditor\.TypeCache$
  - include:
      uidRegex: ^UnityEditor\.TypeCache\.MethodCollection$
  - include:
      uidRegex: ^UnityEditor\.TypeCache\.MethodCollection\.Enumerator$
  - exclude:
      uidRegex: .*
""";

        await File.WriteAllTextAsync(DocFxFilterFilePath, docFxFilterConfigContent, TestContext.Current.CancellationToken);

        var serviceCollection = new ServiceCollection();

        serviceCollection.AddLogging(builder =>
        {
            builder.SetMinimumLevel(LogLevel.Trace);
            builder.AddFakeLogging();
            builder.Services.AddSingleton<ILoggerProvider>(new XUnitLoggerProvider(output, appendScope: false));
        });

        await using ServiceProvider serviceProvider = serviceCollection.BuildServiceProvider();

        FakeLogCollector fakeLogCollector = serviceProvider.GetFakeLogCollector();

        ILoggerFactory loggerFactory = serviceProvider.GetRequiredService<ILoggerFactory>();

        XrefMapService xrefMapService = new(loggerFactory.CreateLogger<XrefMapService>());

        ILogger logger = loggerFactory.CreateLogger<CommandTests>();

        InvocationConfiguration invocationConfiguration = new()
        {
            Error = new CustomStringWriter(logger, LogLevel.Error),
            Output = new CustomStringWriter(logger, LogLevel.Information),
        };

        // Without --apiUrl, 6000.1 links to docs.unity3d.com and 6000.3 to docs.unity.com: both formats are checked online.
        // A type, a method, the two overloads of a constructor, an operator, a lowercase member, a generic type and a type
        // nested twice; only docs.unity3d.com trims UnityEngine and UnityEditor from the href.
        Dictionary<string, Dictionary<string, string>> expectedHrefs = new()
        {
            ["6000.1.1f1"] = new()
            {
                ["UnityEngine.Vector3"] = "https://docs.unity3d.com/6000.1/Documentation/ScriptReference/Vector3.html",
                ["UnityEngine.Vector3.Lerp(UnityEngine.Vector3,UnityEngine.Vector3,System.Single)"] = "https://docs.unity3d.com/6000.1/Documentation/ScriptReference/Vector3.Lerp.html",
                ["UnityEngine.Vector3.#ctor(System.Single,System.Single)"] = "https://docs.unity3d.com/6000.1/Documentation/ScriptReference/Vector3-ctor.html",
                ["UnityEngine.Vector3.#ctor(System.Single,System.Single,System.Single)"] = "https://docs.unity3d.com/6000.1/Documentation/ScriptReference/Vector3-ctor.html",
                ["UnityEngine.Vector3.op_Addition(UnityEngine.Vector3,UnityEngine.Vector3)"] = "https://docs.unity3d.com/6000.1/Documentation/ScriptReference/Vector3-operator_add.html",
                ["UnityEngine.Vector3.zero"] = "https://docs.unity3d.com/6000.1/Documentation/ScriptReference/Vector3-zero.html",
                ["UnityEngine.Pool.ObjectPool`1"] = "https://docs.unity3d.com/6000.1/Documentation/ScriptReference/Pool.ObjectPool_1.html",
                ["UnityEditor.TypeCache.MethodCollection.Enumerator"] = "https://docs.unity3d.com/6000.1/Documentation/ScriptReference/TypeCache.MethodCollection.Enumerator.html",
            },
            ["6000.3.0f1"] = new()
            {
                ["UnityEngine.Vector3"] = "https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/vector3",
                ["UnityEngine.Vector3.Lerp(UnityEngine.Vector3,UnityEngine.Vector3,System.Single)"] = "https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/vector3/lerp",
                ["UnityEngine.Vector3.#ctor(System.Single,System.Single)"] = "https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/vector3/ctor",
                ["UnityEngine.Vector3.#ctor(System.Single,System.Single,System.Single)"] = "https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/vector3/ctor",
                ["UnityEngine.Vector3.op_Addition(UnityEngine.Vector3,UnityEngine.Vector3)"] = "https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/vector3/op-addition",
                ["UnityEngine.Vector3.zero"] = "https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/vector3/zero",
                ["UnityEngine.Pool.ObjectPool`1"] = "https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/pool/objectpool1",
                ["UnityEditor.TypeCache.MethodCollection.Enumerator"] = "https://docs.unity.com/en-us/engine/6000.3/script-reference/unityeditor/typecache/methodcollectionenumerator",
            },
        };

        string[] testedVersions = [.. expectedHrefs.Keys];

        BuildCommand buildCommand = new(loggerFactory);

        string xrefDirectoryName = "test";
        string xrefFileName = "test2.yml";

        string[] buildArgs = [
            "--repositoryPath",
            RepositoryDirectoryPath,
            "--docFxConfigurationFilePath",
            DocFxFilePath,
            "--xrefMapsPath",
            $"{XrefDirectoryPath}/{xrefDirectoryName}/{{0}}/{xrefFileName}"
        ];

        buildArgs = [.. buildArgs, .. testedVersions.SelectMany(v => new string[] { "--repositoryTags", v })];

        Assert.Equal(
            0,
            await buildCommand
                .Parse(buildArgs)
                .InvokeAsync(
                    invocationConfiguration,
                    TestContext.Current.CancellationToken));

        foreach (string testedVersion in testedVersions)
        {
            string xrefFilePath = $"{XrefDirectoryPath}/{xrefDirectoryName}/{testedVersion}/{xrefFileName}";

            Assert.True(File.Exists(xrefFilePath));

            string xrefFileContent = await File.ReadAllTextAsync(xrefFilePath, TestContext.Current.CancellationToken);

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("{FilePath}:\n\n{FileContent}", xrefFilePath, xrefFileContent);
            }
        }

        TestCommand testCommand = new(loggerFactory);

        foreach (string testedVersion in testedVersions)
        {
            fakeLogCollector.Clear();

            string xrefFilePath = $"{XrefDirectoryPath}/{xrefDirectoryName}/{testedVersion}/{xrefFileName}";

            XrefMap xrefMap = await xrefMapService.Load(xrefFilePath, TestContext.Current.CancellationToken);

            AssertHrefs(xrefMap, expectedHrefs[testedVersion]);

            string[] testArgs = [
                "--xrefPath",
                xrefFilePath,
                "--maxAttempts",
                TestMaxAttempts.ToString(CultureInfo.InvariantCulture)
            ];

            Assert.Equal(
                0,
                await testCommand
                    .Parse(testArgs)
                    .InvokeAsync(
                        invocationConfiguration,
                        TestContext.Current.CancellationToken));

            // The test command logs its counts: any warning or error is a failed check.
            Assert.DoesNotContain(fakeLogCollector.GetSnapshot(), r => r.Level >= LogLevel.Warning);
        }
    }

    [Fact]
    public async Task UnityPackage_BuildTest_Success()
    {
        string docFxFileContent = await File.ReadAllTextAsync("docfx.json", TestContext.Current.CancellationToken);

        docFxFileContent = docFxFileContent.Replace("UnityCsReference/Projects/CSharp/*.csproj", "UnityCsReference/InputSystem/**/*.cs");
        docFxFileContent = docFxFileContent.Replace("UnityCsReference/", RepositoryDirectoryName + '/');
        docFxFileContent = docFxFileContent.Replace("filterConfig.yml", DocFxFilterFileName);

        await File.WriteAllTextAsync(DocFxFilePath, docFxFileContent, TestContext.Current.CancellationToken);

        string docFxFilterConfigContent = """
### YamlMime:ManagedReference
---
apiRules:
  - include:
      uidRegex: ^UnityEngine\.InputSystem\.InputSystem
  - include:
      uidRegex: ^UnityEngine\.InputSystem\.InputAction
  - include:
      uidRegex: ^UnityEngine\.InputSystem\.InputActionAsset
  - exclude:
      uidRegex: .*
""";

        await File.WriteAllTextAsync(DocFxFilterFilePath, docFxFilterConfigContent, TestContext.Current.CancellationToken);

        var serviceCollection = new ServiceCollection();

        serviceCollection.AddLogging(builder =>
        {
            builder.SetMinimumLevel(LogLevel.Trace);
            builder.AddFakeLogging();
            builder.Services.AddSingleton<ILoggerProvider>(new XUnitLoggerProvider(output, appendScope: false));
        });

        await using ServiceProvider serviceProvider = serviceCollection.BuildServiceProvider();

        FakeLogCollector fakeLogCollector = serviceProvider.GetFakeLogCollector();

        ILoggerFactory loggerFactory = serviceProvider.GetRequiredService<ILoggerFactory>();

        XrefMapService xrefMapService = new(loggerFactory.CreateLogger<XrefMapService>());

        ILogger logger = loggerFactory.CreateLogger<CommandTests>();

        InvocationConfiguration invocationConfiguration = new()
        {
            Error = new CustomStringWriter(logger, LogLevel.Error),
            Output = new CustomStringWriter(logger, LogLevel.Information),
        };

        string[] testedVersions = ["1.14.0", "1.14.2"];

        // Both versions link to the 1.14 documentation. A type, two overloads of a method and a constructor: a member
        // links to its type's page, with an anchor built from its uid.
        const string ApiUrl = "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.14/api/";
        Dictionary<string, string> expectedHrefs = new()
        {
            ["UnityEngine.InputSystem.InputActionAsset"] = ApiUrl + "UnityEngine.InputSystem.InputActionAsset.html",
            ["UnityEngine.InputSystem.InputActionAsset.FindAction(System.Guid)"] = ApiUrl + "UnityEngine.InputSystem.InputActionAsset.html#UnityEngine_InputSystem_InputActionAsset_FindAction_System_Guid_",
            ["UnityEngine.InputSystem.InputActionAsset.FindAction(System.String,System.Boolean)"] = ApiUrl + "UnityEngine.InputSystem.InputActionAsset.html#UnityEngine_InputSystem_InputActionAsset_FindAction_System_String_System_Boolean_",
            ["UnityEngine.InputSystem.InputAction.#ctor"] = ApiUrl + "UnityEngine.InputSystem.InputAction.html#UnityEngine_InputSystem_InputAction__ctor",
        };

        BuildCommand buildCommand = new(loggerFactory);

        string xrefDirectoryName = "test";
        string xrefFileName = "test2.yml";

        string[] buildArgs = [
            "--repositoryUrl",
            "https://github.com/needle-mirror/com.unity.inputsystem.git",
            "--repositoryPath",
            RepositoryDirectoryPath,
            "--apiUrl",
            "https://docs.unity3d.com/Packages/com.unity.inputsystem@{0}/api/",
            "--docFxConfigurationFilePath",
            DocFxFilePath,
            "--xrefMapsPath",
            $"{XrefDirectoryPath}/{xrefDirectoryName}/{{0}}/{xrefFileName}"
        ];

        buildArgs = [.. buildArgs, .. testedVersions.SelectMany(v => new string[] { "--repositoryTags", v })];

        Assert.Equal(
            0,
            await buildCommand
                .Parse(buildArgs)
                .InvokeAsync(
                    invocationConfiguration,
                    TestContext.Current.CancellationToken));

        foreach (string testedVersion in testedVersions)
        {
            string xrefFilePath = $"{XrefDirectoryPath}/{xrefDirectoryName}/{testedVersion}/{xrefFileName}";

            Assert.True(File.Exists(xrefFilePath));

            string xrefFileContent = await File.ReadAllTextAsync(xrefFilePath, TestContext.Current.CancellationToken);

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("{FilePath}:\n\n{FileContent}", xrefFilePath, xrefFileContent);
            }
        }

        TestCommand testCommand = new(loggerFactory);

        foreach (string testedVersion in testedVersions)
        {
            fakeLogCollector.Clear();

            string xrefFilePath = $"{XrefDirectoryPath}/{xrefDirectoryName}/{testedVersion}/{xrefFileName}";

            XrefMap xrefMap = await xrefMapService.Load(xrefFilePath, TestContext.Current.CancellationToken);

            AssertHrefs(xrefMap, expectedHrefs);

            string[] testArgs = [
                "--xrefPath",
                xrefFilePath,
                "--maxAttempts",
                TestMaxAttempts.ToString(CultureInfo.InvariantCulture)
            ];

            Assert.Equal(
                0,
                await testCommand
                    .Parse(testArgs)
                    .InvokeAsync(
                        invocationConfiguration,
                        TestContext.Current.CancellationToken));

            // The test command logs its counts: any warning or error is a failed check.
            Assert.DoesNotContain(fakeLogCollector.GetSnapshot(), r => r.Level >= LogLevel.Warning);
        }
    }

    /// <summary>
    /// Asserts that <paramref name="xrefMap"/> holds each uid of <paramref name="expectedHrefs"/> once, with its href.
    /// </summary>
    private static void AssertHrefs(XrefMap xrefMap, Dictionary<string, string> expectedHrefs)
    {
        Assert.NotNull(xrefMap.References);

        foreach ((string uid, string href) in expectedHrefs)
        {
            XrefMapReference reference = Assert.Single(xrefMap.References, r => r.Uid == uid);

            Assert.Equal(href, reference.Href);
        }
    }

    public ValueTask InitializeAsync()
    {
        Directory.CreateDirectory(_workingDirectoryPath);

        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        await DisposeAsyncCore().ConfigureAwait(false);

        GC.SuppressFinalize(this);
    }

    protected virtual async ValueTask DisposeAsyncCore()
    {
        const int maxRetries = 3;
        const int delay = 500;

        await DeleteDirectoryWithRetries(_workingDirectoryPath, maxRetries, delay);
    }

    private async Task DeleteDirectoryWithRetries(string directoryPath, int maxRetries, int delay)
    {
        int retries = 0;

        while (retries < maxRetries)
        {
            try
            {
                output.WriteLine($"Trying to delete directory: {directoryPath}");

                TestRepository.Delete(directoryPath);

                output.WriteLine($"Directory deleted: {directoryPath}");

                break;
            }
            catch (Exception e)
            {
                output.WriteLine($"Error deleting directory: {directoryPath}. Error: {e}");

                retries++;

                if (retries < maxRetries)
                {
                    output.WriteLine($"Retrying in {delay}ms...");

                    await Task.Delay(delay);
                }
                else
                {
                    output.WriteLine("Retry limit reached.");
                }
            }
        }
    }
}
