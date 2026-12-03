using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using Moq;

using Tgstation.Server.Api.Models;
using Tgstation.Server.Api.Models.Internal;
using Tgstation.Server.Host.Components.Deployment;
using Tgstation.Server.Host.IO;
using Tgstation.Server.Host.Jobs;
using Tgstation.Server.Host.System;

namespace Tgstation.Server.Host.Components.Engine.Tests
{
	[TestClass]
	public sealed class TestRustDreamInstaller
	{
		[TestMethod]
		public void TestFormatsCompilerAndServerArguments()
		{
			var installation = new RustDreamInstallation(Mock.Of<IIOManager>(), MakeVersion(), "byond-dmb", "DreamMaker", Task.CompletedTask);
			Assert.AreEqual("-clean -DTEST -DRUSTDREAM \"project folder/world.dme\"", installation.FormatCompilerArguments("project folder/world.dme", " -DTEST "));

			var provider = Mock.Of<IDmbProvider>(provider => provider.DmbName == "test world.dmb");
			var parameters = new Dictionary<string, string> { ["session"] = "a b\"&" };
			var launch = new DreamDaemonLaunchParameters
			{
				Port = 1337,
				SecurityLevel = DreamDaemonSecurity.Ultrasafe,
				AdditionalParameters = "title=quote\" value",
			};
			Assert.AreEqual(
				"\"test world.dmb\" --auto --listen 0.0.0.0:1337 --ultrasafe --params \"session=a+b%22%26&title=quote\\\" value\"",
				installation.FormatServerArguments(provider, parameters, launch, "unused", null));
		}

		[TestMethod]
		public async Task TestRequiresBundledCompilerBeforeMarkingExecutables()
		{
			var ioManager = CreateFileManager();
			ioManager.Setup(io => io.FileExists(It.IsAny<string>(), It.IsAny<CancellationToken>()))
				.Returns((string path, CancellationToken _) => Task.FromResult(Path.GetFileName(path) == "byond-dmb"));
			var postWrite = new Mock<IPostWriteHandler>(MockBehavior.Strict);
			var installer = new RustDreamInstaller(ioManager.Object, Mock.Of<ILogger<RustDreamInstaller>>(), Mock.Of<IPlatformIdentifier>(), postWrite.Object);
			var error = await Assert.ThrowsExactlyAsync<JobException>(() => installer.Install(MakeVersion(), "install", false, default).AsTask());
			StringAssert.Contains(error.Message, "bin/DreamMaker");
			postWrite.VerifyNoOtherCalls();
		}

		[TestMethod]
		public async Task TestGeneratesLinuxCompilerWrapperAndMarksExecutables()
		{
			var ioManager = CreateFileManager();
			ioManager.Setup(io => io.FileExists(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
			var postWrite = new Mock<IPostWriteHandler>();
			var installer = new RustDreamInstaller(ioManager.Object, Mock.Of<ILogger<RustDreamInstaller>>(), Mock.Of<IPlatformIdentifier>(), postWrite.Object);
			var installation = await installer.Install(MakeVersion(), "install", false, default);
			Assert.AreEqual(Path.Combine("install", "bin", "DreamMaker.sh"), installation.CompilerExePath);
			Assert.AreEqual(Path.Combine("install", "bin", "byond-dmb"), installation.ServerExePath);
			ioManager.Verify(io => io.WriteAllBytes(Path.Combine("install", "bin", "DreamMaker.sh"), It.IsNotNull<byte[]>(), default), Times.Once);
			foreach (var exe in new[] { "byond-dmb", "DreamMaker", "DreamMaker.sh" })
				postWrite.Verify(handler => handler.HandleWrite(Path.Combine("install", "bin", exe)), Times.Once);
		}

		[TestMethod]
		public async Task TestWindowsUsesBundledExecutables()
		{
			var ioManager = CreateFileManager();
			ioManager.Setup(io => io.FileExists(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
			var platform = Mock.Of<IPlatformIdentifier>(platform => platform.IsWindows);
			var postWrite = new Mock<IPostWriteHandler>(MockBehavior.Strict);
			var installer = new RustDreamInstaller(ioManager.Object, Mock.Of<ILogger<RustDreamInstaller>>(), platform, postWrite.Object);
			var installation = await installer.Install(MakeVersion(), "install", false, default);
			Assert.AreEqual(Path.Combine("install", "bin", "dm.exe"), installation.CompilerExePath);
			Assert.AreEqual(Path.Combine("install", "bin", "byond-dmb.exe"), installation.ServerExePath);
			postWrite.VerifyNoOtherCalls();
		}

		[TestMethod]
		[DataRow("/outside")]
		[DataRow("../outside")]
		[DataRow("bin\\..\\outside")]
		[DataRow("C:outside")]
		public async Task TestRejectsUnsafePackagePathsBeforeExtraction(string unsafePath)
		{
			var ioManager = new Mock<IIOManager>(MockBehavior.Strict);
			var zip = new MemoryStream();
			await using var data = new ZipStreamEngineInstallationData(ioManager.Object, zip);
			using (var archive = new ZipArchive(zip, ZipArchiveMode.Create, true))
			{
				archive.CreateEntry("bin/byond-dmb");
				archive.CreateEntry(unsafePath);
			}

			zip.Position = 0;
			await Assert.ThrowsExactlyAsync<JobException>(() => data.ExtractToPath("install", default).AsTask());
			ioManager.VerifyNoOtherCalls();
		}

		static EngineVersion MakeVersion() => new()
		{
			Engine = EngineType.RustDream,
			SourceSHA = "6894ba0702c1764d333eb52aa0cc211d62e2cb1c",
		};

		static Mock<IIOManager> CreateFileManager()
		{
			var manager = new Mock<IIOManager>();
			manager.Setup(io => io.ResolvePath(It.IsAny<string>())).Returns((string path) => path);
			manager.Setup(io => io.ConcatPath(It.IsNotNull<string[]>())).Returns<string[]>(Path.Combine);
			manager.Setup(io => io.CreateResolverForSubdirectory(It.IsAny<string>())).Returns(manager.Object);
			return manager;
		}
	}
}
