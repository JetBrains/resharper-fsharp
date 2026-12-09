namespace JetBrains.ReSharper.Plugins.FSharp.Psi.Services.Util

open JetBrains.ReSharper.Plugins.FSharp.Psi
open JetBrains.ReSharper.Psi

[<Language(typeof<FSharpLanguage>)>]
type FSharpModificationUtil() =
    interface IFSharpModificationUtil with
        member this.SetPatternFcsType(pattern, fcsType) =
            TypeAnnotationUtil.specifyPatternType fcsType pattern

        member this.SetTypeOwnerFcsType(typeUsageOwnerNode, fcsType) =
            TypeAnnotationUtil.setTypeOwnerType fcsType typeUsageOwnerNode

        member this.ReplaceWithFcsType(typeUsage, fcsType) =
            FSharpTypeUsageUtil.updateTypeUsage fcsType typeUsage

        member this.SetPatternTypeUsage(pattern, typeUsage) =
            TypeAnnotationUtil.setPatternTypeUsage pattern typeUsage

        member this.MakeVirtual(memberDecl) =
            VirtualMemberUtil.makeVirtual memberDecl
