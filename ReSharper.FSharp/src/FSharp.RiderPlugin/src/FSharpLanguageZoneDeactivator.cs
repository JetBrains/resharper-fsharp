using JetBrains.Application.BuildScript.Application.Zones;
using JetBrains.Application.Environment;
using JetBrains.Rider.Backend.Env;

namespace JetBrains.ReSharper.Plugins.FSharp.RiderPlugin;

[ZoneActivator]
[ZoneMarker]
public class FSharpLanguageZoneDeactivator(RiderPluginManager riderPluginManager)
  : RiderPluginZoneActivator(riderPluginManager, FSharpPlugin.Id),
    IDeactivateDynamic<ILanguageFSharpZone>,
    IRequire<IRiderBackendSharedFeatureEnvironmentZone>;
