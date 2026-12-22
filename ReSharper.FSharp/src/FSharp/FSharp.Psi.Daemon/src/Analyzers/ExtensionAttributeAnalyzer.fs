namespace JetBrains.ReSharper.Plugins.FSharp.Psi.Daemon.Analyzers

open JetBrains.ReSharper.Feature.Services.Daemon
open JetBrains.ReSharper.Plugins.FSharp.Psi.Features.Daemon.Highlightings
open JetBrains.ReSharper.Plugins.FSharp.Psi.Features.Util
open JetBrains.ReSharper.Plugins.FSharp.Psi.Impl
open JetBrains.ReSharper.Plugins.FSharp.Psi.Tree
open JetBrains.ReSharper.Psi
open JetBrains.ReSharper.Psi.ExtensionsAPI.Caches2

[<ElementProblemAnalyzer(typeof<IFSharpTypeElementDeclaration>,
                         HighlightingTypes = [| typeof<ExtensionAttributeIsRedundantWarning>
                                                typeof<ExtensionMemberShouldBeStaticWarning> |])>]
type  ExtensionAttributeAnalyzer() =
    inherit ElementProblemAnalyzer<IFSharpTypeElementDeclaration>()

    let mayHaveExtensions (typeElement: TypeElement) =
        typeElement.EnumerateParts()
        |> Seq.exists (fun p -> p.ExtensionMemberInfos.Length > 0)

    let isExtension attr =
        FSharpAttributesUtil.resolvesToType PredefinedType.EXTENSION_ATTRIBUTE_CLASS attr

    override x.Run(typeDeclaration, data, consumer) =
        match typeDeclaration.DeclaredElement.As<TypeElement>() with
        | null -> ()
        | typeElement ->

        let mutable typeDeclHasExtensionAttr = false
        let membersMayHaveExtensionAttrs = mayHaveExtensions typeElement

        for attr in typeDeclaration.GetAttributes() do
            if not typeDeclHasExtensionAttr && isExtension attr then
                typeDeclHasExtensionAttr <- true

                if data.IsFSharp80Supported then
                    consumer.AddHighlighting(ExtensionAttributeIsRedundantWarning(attr))

        if not typeDeclHasExtensionAttr && not membersMayHaveExtensionAttrs then () else

        for memberDecl in typeDeclaration.MemberDeclarations do
            for attr in memberDecl.GetAttributes() do
                if not (isExtension attr) then () else

                let memberDeclaration = memberDecl.As<IMemberDeclaration>()
                if isNotNull memberDeclaration && not memberDeclaration.IsStatic then
                    consumer.AddHighlighting(ExtensionMemberShouldBeStaticWarning(attr))
