using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;

using Tgstation.Server.Api.Models;
using Tgstation.Server.Api.Models.Internal;
using Tgstation.Server.Host.Components.Deployment;
using Tgstation.Server.Host.IO;

namespace Tgstation.Server.Host.Components.Engine
{
	/// <summary>
	/// Launch configuration for RustDream and its privately bundled Dream Maker.
	/// </summary>
	sealed class RustDreamInstallation : EngineInstallationBase
	{
		/// <inheritdoc />
		public override EngineVersion Version { get; }

		/// <inheritdoc />
		public override string ServerExePath { get; }

		/// <inheritdoc />
		public override string CompilerExePath { get; }

		/// <inheritdoc />
		public override bool HasStandardOutput => true;

		/// <inheritdoc />
		public override bool PreferFileLogging => false;

		/// <inheritdoc />
		public override bool PromptsForNetworkAccess => false;

		/// <inheritdoc />
		public override bool UseDotnetDump => false;

		/// <inheritdoc />
		public override Task InstallationTask { get; }

		/// <summary>
		/// Quote one value for the process argument parser, including any embedded quotes and final slashes.
		/// </summary>
		/// <param name="value">One argument.</param>
		/// <returns>The quoted argument.</returns>
		static string QuoteArgument(string value)
		{
			var builder = new StringBuilder().Append('"');
			var slashes = 0;
			foreach (var ch in value)
			{
				if (ch == '\\')
				{
					++slashes;
					continue;
				}

				if (ch == '"')
					builder.Append('\\', slashes + 1);

				builder.Append('\\', slashes).Append(ch);
				slashes = 0;
			}

			return builder.Append('\\', slashes * 2).Append('"').ToString();
		}

		/// <summary>
		/// Initializes a new instance of the <see cref="RustDreamInstallation"/> class.
		/// </summary>
		/// <param name="ioManager">The file manager rooted at the installation.</param>
		/// <param name="version">The engine version.</param>
		/// <param name="serverExePath">The RustDream executable.</param>
		/// <param name="compilerExePath">The bundled Dream Maker executable or wrapper.</param>
		/// <param name="installationTask">The deployment task.</param>
		public RustDreamInstallation(IIOManager ioManager, EngineVersion version, string serverExePath, string compilerExePath, Task installationTask)
			: base(ioManager)
		{
			Version = version ?? throw new ArgumentNullException(nameof(version));
			ServerExePath = serverExePath ?? throw new ArgumentNullException(nameof(serverExePath));
			CompilerExePath = compilerExePath ?? throw new ArgumentNullException(nameof(compilerExePath));
			InstallationTask = installationTask ?? throw new ArgumentNullException(nameof(installationTask));
		}

		/// <inheritdoc />
		public override string FormatServerArguments(
			IDmbProvider dmbProvider,
			IReadOnlyDictionary<string, string>? parameters,
			DreamDaemonLaunchParameters launchParameters,
			string accessIdentifier,
			string? logFilePath)
		{
			ArgumentNullException.ThrowIfNull(dmbProvider);
			ArgumentNullException.ThrowIfNull(launchParameters);
			ArgumentNullException.ThrowIfNull(accessIdentifier);

			var security = launchParameters.SecurityLevel switch
			{
				DreamDaemonSecurity.Trusted => "--trusted",
				DreamDaemonSecurity.Safe => "--safe",
				DreamDaemonSecurity.Ultrasafe => "--ultrasafe",
				_ => throw new ArgumentOutOfRangeException(nameof(launchParameters), "Unsupported RustDream security level."),
			};
			var encodedParameters = EncodeParameters(parameters, launchParameters);
			var arguments = String.Format(
				CultureInfo.InvariantCulture,
				"{0} --auto --listen 0.0.0.0:{1} {2}",
				QuoteArgument(dmbProvider.DmbName),
				launchParameters.Port!.Value,
				security);
			return encodedParameters.Length == 0 ? arguments : $"{arguments} --params {QuoteArgument(encodedParameters)}";
		}

		/// <inheritdoc />
		public override string FormatCompilerArguments(string dmePath, string? additionalArguments)
		{
			ArgumentNullException.ThrowIfNull(dmePath);
			var extra = String.IsNullOrWhiteSpace(additionalArguments) ? String.Empty : $" {additionalArguments.Trim()}";
			return $"-clean{extra} -DRUSTDREAM {QuoteArgument(dmePath)}";
		}
	}
}
