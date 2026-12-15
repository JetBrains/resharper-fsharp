namespace JetBrains.ReSharper.Plugins.FSharp.Tests.Features

open System
open System.Reflection
open System.Threading
open JetBrains.ReSharper.Plugins.FSharp.Tests
open JetBrains.TestFramework
open NUnit.Framework

[<assembly: Apartment(ApartmentState.STA)>]
do()

[<SetUpFixture>]
type PsiFeaturesTestEnvironmentAssembly() =
    inherit ExtensionTestEnvironmentAssembly<IFSharpTestsEnvZone>()

    // The compiler service loads a type provider design-time assembly into the default load context.
    // A test runner can keep FSharp.Core in another load context, where the default one does not find it.
    let resolveFSharpCore =
        ResolveEventHandler(fun _ args ->
            if AssemblyName(args.Name).Name = "FSharp.Core" then typeof<unit>.Assembly else null)

    override this.SetUp() =
        AppDomain.CurrentDomain.add_AssemblyResolve resolveFSharpCore
        base.SetUp()
