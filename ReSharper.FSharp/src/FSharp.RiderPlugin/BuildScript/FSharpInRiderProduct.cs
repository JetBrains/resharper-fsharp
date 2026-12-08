using JetBrains.Application.BuildScript.Compile;
using JetBrains.Application.BuildScript.Solution;
using JetBrains.Build;
using JetBrains.Rider.Backend.BuildScript;
using JetBrains.Util;

namespace JetBrains.ReSharper.Plugins.FSharp.RiderPlugin.BuildScript;

/// <summary>
///   Defines a bundled plugin which drives adding the referenced packages as a plugin for Rider.
/// </summary>
public class FSharpInRiderProduct
{
  public static readonly SubplatformName ThisSubplatformName = new((RelativePath)"Plugins" / "resharper-fsharp" / "ReSharper.FSharp" / "src" / "FSharp.RiderPlugin");

  public static readonly RelativePath PluginFolder = RiderLocations.PluginsFolder / "rider-fsharp";

  public const string ProductTechnicalName = "FSharp";

  [BuildStep]
  public static SubplatformComponentForPackagingFast[] ProductMetaDependency(AllAssembliesOnSources allassSrc) =>
    RiderProductComponents.CreateIfOnSources(allassSrc, ThisSubplatformName);

  public class Debugger
  {
    public static readonly SubplatformName DebuggerSubplatformName = new((RelativePath)"Plugins" / "resharper-fsharp" / "ReSharper.FSharp" / "src" / "FSharp.Debugger");

    public static readonly RelativePath DebuggerFolder = PluginFolder / "dotnetDebuggerWorker";

    public const string ProductTechnicalName = "FSharp.Debugger";

    [BuildStep]
    public static SubplatformComponentForPackagingFast[] ProductMetaDependency(AllAssembliesOnSources allassSrc) =>
      RiderProductComponents.CreateIfOnSources(allassSrc, DebuggerSubplatformName);
  }


  public class Fantomas
  {
    public static readonly SubplatformName FantomasSubplatformName = new((RelativePath)"Plugins" / "resharper-fsharp" / "ReSharper.FSharp" / "src" / "FSharp.Fantomas.Host");

    public static readonly RelativePath FantomasFolder = PluginFolder / FSharpPlugin.FantomasFolderName;

    public const string ProductTechnicalName = "FSharp.Fantomas";

    [BuildStep]
    public static SubplatformComponentForPackagingFast[] ProductMetaDependency(AllAssembliesOnSources allassSrc) =>
      RiderProductComponents.CreateIfOnSources(allassSrc, FantomasSubplatformName);
  }

  public class TypeProviders
  {
    public static readonly SubplatformName TypeProvidersSubplatformName = new((RelativePath)"Plugins" / "resharper-fsharp" / "ReSharper.FSharp" / "src" / "FSharp.TypeProviders.Host");

    public static readonly RelativePath TypeProvidersFolder = PluginFolder / FSharpPlugin.TypeProvidersFolderName;

    public const string ProductTechnicalName = "FSharp.TypeProviders";

    [BuildStep]
    public static SubplatformComponentForPackagingFast[] ProductMetaDependency(AllAssembliesOnSources allassSrc) =>
      RiderProductComponents.CreateIfOnSources(allassSrc, TypeProvidersSubplatformName);
  }
}
