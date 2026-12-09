namespace JetBrains.ReSharper.Plugins.FSharp.Tests.Intentions.Intentions

open JetBrains.ReSharper.Feature.Services.ContextActions
open JetBrains.ReSharper.FeaturesTestFramework.Intentions
open JetBrains.ReSharper.Plugins.FSharp
open JetBrains.ReSharper.Plugins.FSharp.Tests


[<AbstractClass; FSharpTest>]
type FSharpContextActionExecuteTestBase<'T when 'T :> IContextAction and 'T: not struct>() =
    inherit ContextActionExecuteTestBase<'T>()

    override x.RelativeTestDataPath = "features/intentions/" + x.ExtraPath

    member x.DoNamedTestWithSignature() =
        let testName = x.TestMethodName
        let fsExt = FSharpProjectFileType.FsExtension
        let fsiExt = FSharpSignatureProjectFileType.FsiExtension
        x.DoTestSolution(testName + fsiExt, testName + fsExt)


[<AbstractClass; FSharpTest>]
type FSharpContextActionAvailabilityTestBase<'T when 'T :> IContextAction and 'T: not struct>() =
    inherit ContextActionAvailabilityTestBase<'T>()

    override x.RelativeTestDataPath = "features/intentions/" + x.ExtraPath + "/availability"
