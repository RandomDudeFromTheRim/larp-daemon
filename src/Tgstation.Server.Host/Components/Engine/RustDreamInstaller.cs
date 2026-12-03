using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.Extensions.Logging;

using Tgstation.Server.Api.Models;
using Tgstation.Server.Host.IO;
using Tgstation.Server.Host.Jobs;
using Tgstation.Server.Host.System;

namespace Tgstation.Server.Host.Components.Engine
{
	/// <summary>
	/// Installs RustDream from an operator-provided package.
	/// </summary>
	sealed class RustDreamInstaller : EngineInstallerBase
	{
		/// <summary>
		/// The generated compiler wrapper, which keeps the compiler's native libraries in its own search path.
		/// </summary>
		const string CompilerWrapper = "#!/bin/sh\nBASEDIR=$(dirname \"$0\")\nexport LD_LIBRARY_PATH=\"$BASEDIR${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}\"\nexec \"$BASEDIR/DreamMaker\" \"$@\"\n";

		/// <summary>
		/// Filesystem-specific executable permission handling.
		/// </summary>
		readonly IPostWriteHandler postWriteHandler;

		/// <summary>
		/// Whether this installation uses Windows executables.
		/// </summary>
		readonly bool windows;

		/// <inheritdoc />
		protected override EngineType TargetEngineType => EngineType.RustDream;

		/// <summary>
		/// Initializes a new instance of the <see cref="RustDreamInstaller"/> class.
		/// </summary>
		/// <param name="ioManager">The installation file manager.</param>
		/// <param name="logger">The installer logger.</param>
		/// <param name="platform">The host platform.</param>
		/// <param name="postWriteHandler">Executable permission handling.</param>
		public RustDreamInstaller(IIOManager ioManager, ILogger<RustDreamInstaller> logger, IPlatformIdentifier platform, IPostWriteHandler postWriteHandler)
			: base(ioManager, logger)
		{
			ArgumentNullException.ThrowIfNull(platform);
			windows = platform.IsWindows;
			this.postWriteHandler = postWriteHandler ?? throw new ArgumentNullException(nameof(postWriteHandler));
		}

		/// <inheritdoc />
		public override async ValueTask<IEngineInstallation> GetInstallation(EngineVersion version, string path, Task installationTask, CancellationToken cancellationToken)
		{
			CheckVersionValidity(version);
			ArgumentNullException.ThrowIfNull(installationTask);

			var bin = IOManager.ConcatPath(path, "bin");
			var runtime = IOManager.ResolvePath(IOManager.ConcatPath(bin, windows ? "byond-dmb.exe" : "byond-dmb"));
			var compiler = IOManager.ResolvePath(IOManager.ConcatPath(bin, windows ? "dm.exe" : "DreamMaker.sh"));
			if (installationTask.IsCompletedSuccessfully)
			{
				await RequireFile(runtime, cancellationToken);
				await RequireFile(compiler, cancellationToken);
			}

			return new RustDreamInstallation(IOManager.CreateResolverForSubdirectory(path), version, runtime, compiler, installationTask);
		}

		/// <inheritdoc />
		public override ValueTask<IEngineInstallationData> DownloadVersion(EngineVersion version, JobProgressReporter jobProgressReporter, CancellationToken cancellationToken)
		{
			CheckVersionValidity(version);
			throw new JobException("RustDream is installed from a private archive. Upload a ZIP containing the platform's RustDream runtime and BYOND Dream Maker with its libraries.");
		}

		/// <inheritdoc />
		public override Task CleanCache(CancellationToken cancellationToken) => Task.CompletedTask;

		/// <inheritdoc />
		public override ValueTask UpgradeInstallation(EngineVersion version, string path, CancellationToken cancellationToken)
			=> ValueTask.CompletedTask;

		/// <inheritdoc />
		public override ValueTask TrustDmbPath(EngineVersion version, string fullDmbPath, CancellationToken cancellationToken)
			=> ValueTask.CompletedTask;

		/// <inheritdoc />
		protected override async ValueTask InstallImpl(EngineVersion version, string path, bool deploymentPipelineProcesses, CancellationToken cancellationToken)
		{
			var bin = IOManager.ConcatPath(path, "bin");
			var runtime = IOManager.ConcatPath(bin, windows ? "byond-dmb.exe" : "byond-dmb");
			var compiler = IOManager.ConcatPath(bin, windows ? "dm.exe" : "DreamMaker");
			await RequireFile(runtime, cancellationToken);
			await RequireFile(compiler, cancellationToken);
			await RequireFile(IOManager.ConcatPath(bin, windows ? "byondcore.dll" : "libbyond.so"), cancellationToken);
			if (windows)
				return;

			var wrapper = IOManager.ConcatPath(bin, "DreamMaker.sh");
			await IOManager.WriteAllBytes(wrapper, Encoding.UTF8.GetBytes(CompilerWrapper), cancellationToken);
			postWriteHandler.HandleWrite(IOManager.ResolvePath(runtime));
			postWriteHandler.HandleWrite(IOManager.ResolvePath(compiler));
			postWriteHandler.HandleWrite(IOManager.ResolvePath(wrapper));
		}

		/// <summary>
		/// Checks whether an expected file was included in the archive.
		/// </summary>
		/// <param name="path">The expected file.</param>
		/// <param name="cancellationToken">The cancellation token.</param>
		/// <returns>A task representing the check.</returns>
		async ValueTask RequireFile(string path, CancellationToken cancellationToken)
		{
			if (!await IOManager.FileExists(path, cancellationToken))
				throw new JobException($"RustDream package is missing bin/{Path.GetFileName(path)}.");
		}
	}
}
