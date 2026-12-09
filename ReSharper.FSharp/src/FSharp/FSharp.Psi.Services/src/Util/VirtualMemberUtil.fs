[<RequireQualifiedAccess>]
module JetBrains.ReSharper.Plugins.FSharp.Psi.Services.Util.VirtualMemberUtil

open System.Linq
open FSharp.Compiler.Symbols
open FSharp.Compiler.Syntax
open JetBrains.ReSharper.Plugins.FSharp.Psi
open JetBrains.ReSharper.Plugins.FSharp.Psi.Features.Util
open JetBrains.ReSharper.Plugins.FSharp.Psi.Features.Util.FcsTypeUtil
open JetBrains.ReSharper.Plugins.FSharp.Psi.Impl
open JetBrains.ReSharper.Plugins.FSharp.Psi.Parsing
open JetBrains.ReSharper.Plugins.FSharp.Psi.Tree
open JetBrains.ReSharper.Plugins.FSharp.Util
open JetBrains.ReSharper.Psi
open JetBrains.ReSharper.Psi.ExtensionsAPI
open JetBrains.ReSharper.Psi.ExtensionsAPI.Tree
open JetBrains.ReSharper.Psi.Tree
open JetBrains.ReSharper.Psi.Util

let canMakeDefault (decl: IOverridableMemberDeclaration) =
    // todo: operators
    not (PrettyNaming.IsOperatorDisplayName decl.SourceName) &&
    not (decl.Attributes.HasAttribute(FSharpImplUtil.CompiledName)) &&
    not (decl.IsInTypeExtension())

let canHaveVirtualMembers (typeElement: ITypeElement) =
    typeElement :? IClass && not (typeElement.IsFSharpSimpleType())

let hasNonLiteralUnitParameter (decl: IOverridableMemberDeclaration) (mfv: FSharpMemberOrFunctionOrValue) =
    let patterns = decl.GetParameterPatterns()
    let paramGroups = getNonEmptyParameterGroups mfv

    Seq.zip patterns paramGroups
    |> Seq.exists (fun (pattern, paramGroup) ->
        paramGroup.Length = 1 && paramGroup[0].Type.IsUnitType && not (pattern :? IUnitPat))

let getOwnTypeParameters (decl: IOverridableMemberDeclaration) =
    let fsMember = decl.DeclaredElement :?> IFSharpMember
    fsMember.GetFcsTypeParameters() |> Seq.toList

let hasUnsupportedConstraints (memberDecl: IMemberDeclaration) =
    let displayContext = getEmptyDisplayContext memberDecl
    let constraints = getOwnTypeParameters memberDecl |> tryGetConstraintTexts displayContext
    constraints |> List.exists Option.isNone

let getDeclarationSymbol (decl: IOverridableMemberDeclaration) =
    let fsMember = decl.DeclaredElement :?> IFSharpMember
    fsMember.Mfv

let canAddAbstractMember (decl: IOverridableMemberDeclaration) =
    let mfv = getDeclarationSymbol decl
    isNotNull mfv &&

    // `M(u: unit)` can't implement `abstract M: unit -> _`.
    not (hasNonLiteralUnitParameter decl mfv) &&

    match decl.DeclaredElement, decl with
    | :? IFSharpProperty as property, _ ->
        // `abstract P: unit with set` isn't allowed.
        let hasUnitSetter = property.HasAccessor(AccessorKind.SETTER) && mfv.ReturnParameter.Type.IsUnitType
        not hasUnitSetter

    | :? IMethod, (:? IMemberDeclaration as memberDecl) -> not (hasUnsupportedConstraints memberDecl)
    | :? IMethod, :? IMemberSignature -> true
    | _ -> false

let isAbstractOrOverride (decl: IOverridableMemberDeclaration) =
    decl :? IAbstractMemberDeclaration || decl.IsOverride

let getSignaturesAndImplementations (fsMember: IFSharpMember) =
    let nonVirtualDecls =
        fsMember.GetDeclarations().OfType<IOverridableMemberDeclaration>()
        |> Seq.filter (not << isAbstractOrOverride)

    nonVirtualDecls
    |> Seq.sortBy (fun decl -> decl.GetTreeStartOffset().Offset)
    |> Seq.toList
    |> List.partition (fun decl -> decl :? IMemberSignature)

let canMakeVirtual (decl: IOverridableMemberDeclaration) =
    let fsMember = decl.DeclaredElement.As<IFSharpMember>()

    isNotNull fsMember &&
    not (isAbstractOrOverride decl) &&
    not fsMember.IsStatic &&
    canHaveVirtualMembers fsMember.ContainingType &&

    let signatures, implementations = getSignaturesAndImplementations fsMember
    let decls = signatures @ implementations

    List.forall canMakeDefault decls &&
    List.forall canAddAbstractMember decls &&

    let hidesOverridableMember =
        fsMember.GetHiddenMembers() |> Seq.exists (fun hiddenMember -> hiddenMember.Member.CanBeOverridden())

    not hidesOverridableMember

let prettifyTypes (mfv: FSharpMemberOrFunctionOrValue) (types: FSharpType list) =
    // The member type keeps the type parameter names distinct from the ones of the containing type.
    let memberTypeAndTypes = ResizeArray(mfv.FullType :: types)
    FSharpType.Prettify(memberTypeAndTypes) |> Seq.tail |> Seq.toList

let getPrettifiedTypeParameters (types: FSharpType list) (prettifiedTypes: FSharpType list) =
    let typeParameters = List.collect getTypeParameters types
    let prettifiedTypeParameters = List.collect getTypeParameters prettifiedTypes
    List.zip typeParameters prettifiedTypeParameters |> dict

type MemberTypes =
    { TypeParameters: FSharpGenericParameter list
      ParameterGroups: (FSharpParameter * FSharpType) list list
      ReturnType: FSharpType }

let getPrettifiedMemberTypes (decl: IOverridableMemberDeclaration) =
    let mfv = getDeclarationSymbol decl
    let typeParameters = getOwnTypeParameters decl
    let paramGroups = getNonEmptyParameterGroups mfv

    let constraintTypes = getTypeParameterConstraintTypes typeParameters
    let paramTypes = paramGroups |> List.concat |> List.map getParameterType
    let types = constraintTypes @ paramTypes @ [ mfv.ReturnParameter.Type ]

    let prettifiedTypes = prettifyTypes mfv types
    let prettifiedTypeParameters = getPrettifiedTypeParameters types prettifiedTypes

    let prettifyTypeParameter (typeParameter: FSharpGenericParameter) =
        let isUsedInSignatureTypes, prettifiedTypeParameter = prettifiedTypeParameters.TryGetValue(typeParameter)
        if isUsedInSignatureTypes then prettifiedTypeParameter else typeParameter

    let signatureTypes = List.skip constraintTypes.Length prettifiedTypes

    let paramGroups, returnTypes =
        (signatureTypes, paramGroups)
        ||> List.mapFold (fun types paramGroup ->
            let paramTypes, types = List.splitAt paramGroup.Length types
            List.zip paramGroup paramTypes, types)

    { TypeParameters = List.map prettifyTypeParameter typeParameters
      ParameterGroups = paramGroups
      ReturnType = List.exactlyOne returnTypes }

let needsParensInParameter (fcsType: FSharpType) =
    not fcsType.IsAbbreviation &&
    (fcsType.IsFunctionType || fcsType.IsTupleType && not fcsType.IsStructTupleType)

let needsParensInReturnType (fcsType: FSharpType) =
    not fcsType.IsAbbreviation && fcsType.IsFunctionType

let getTypeText (displayContext: FSharpDisplayContext) needsParens (fcsType: FSharpType) =
    let text = fcsType.Format(displayContext)
    if needsParens fcsType then $"({text})" else text

let getParameterText (displayContext: FSharpDisplayContext) (param: FSharpParameter, fcsType: FSharpType)
        (attributeLists: IAttributeList list) =
    let typeText = getTypeText displayContext needsParensInParameter fcsType

    match param.Name with
    | Some name ->
        let attributes =
            attributeLists
            |> List.map (fun attributeList -> attributeList.GetText() + " ")
            |> String.concat ""

        let optionalMark = if param.IsOptionalArg then "?" else ""
        let name = FSharpNamingService.mangleNameIfNecessary name
        $"{attributes}{optionalMark}{name}: {typeText}"
    | None -> typeText

let getParameterGroupTexts (displayContext: FSharpDisplayContext) (decl: IOverridableMemberDeclaration)
        (memberTypes: MemberTypes) =
    let attributeListGroups = FSharpAttributesUtil.getParameterAttributeListGroups decl

    (memberTypes.ParameterGroups, attributeListGroups)
    ||> List.map2 (fun paramGroup attributeLists ->
        (paramGroup, attributeLists)
        ||> List.map2 (getParameterText displayContext)
        |> String.concat " * ")

let getMethodTypeParameterListText (displayContext: FSharpDisplayContext) (memberDecl: IMemberDeclaration)
        (typeParameters: FSharpGenericParameter list) =
    let constraints = tryGetConstraintTexts displayContext typeParameters |> List.choose id
    let needsTypeParameterList = isNotNull memberDecl.TypeParameterList || not constraints.IsEmpty

    // `>:` is parsed as an operator.
    if needsTypeParameterList then getTypeParameterListText typeParameters constraints + " " else ""

let getAccessorsText (property: IFSharpProperty) =
    match property.HasAccessor(AccessorKind.GETTER), property.HasAccessor(AccessorKind.SETTER) with
    | true, true -> " with get, set"
    | false, true -> " with set"
    // An abstract member with parameters and without accessors is a method.
    | _ -> if property.IsIndexerLike then " with get" else ""

let getAbstractMemberText (implDecl: IOverridableMemberDeclaration) (memberTypes: MemberTypes) =
    let displayContext = getEmptyDisplayContext implDecl
    let name = implDecl.NameIdentifier.GetText()

    let paramGroupTexts = getParameterGroupTexts displayContext implDecl memberTypes
    let returnTypeText = getTypeText displayContext needsParensInReturnType memberTypes.ReturnType
    let signature = paramGroupTexts @ [ returnTypeText ] |> String.concat " -> "

    match implDecl.DeclaredElement with
    | :? IFSharpProperty as property ->
        let accessors = getAccessorsText property
        $"abstract {name}: {signature}{accessors}"

    | _ ->
        let memberDecl = implDecl :?> IMemberDeclaration
        let typeParameterList = getMethodTypeParameterListText displayContext memberDecl memberTypes.TypeParameters

        $"abstract {name}{typeParameterList}: {signature}"

let moveXmlDoc (sourceDecl: IFSharpDeclaration) (targetDecl: IFSharpDeclaration) =
    let xmlDocBlock = sourceDecl.XmlDocBlock
    if isNull xmlDocBlock then () else

    let whitespaceAfter = xmlDocBlock.RightSiblings() |> Seq.takeWhile isWhitespace |> Seq.toList
    let xmlDocWithWhitespace = xmlDocBlock :> ITreeNode :: whitespaceAfter

    use disableFormatter = new DisableCodeFormatter()
    addNodesBefore targetDecl.FirstChild xmlDocWithWhitespace |> ignore
    deleteChildRange xmlDocBlock (List.last xmlDocWithWhitespace)

let makePublic (decl: IOverridableMemberDeclaration) =
    decl.SetAccessRights(AccessRights.PUBLIC)

    for accessorDecl in decl.AccessorDeclarations do
        accessorDecl.SetAccessRights(AccessRights.PUBLIC)

let makeDefault (decl: IOverridableMemberDeclaration) =
    makePublic decl
    decl.RemoveInline()
    replaceWithToken decl.MemberKeyword FSharpTokenType.DEFAULT

let addAbstractMember (decl: IOverridableMemberDeclaration) (attributeLists: IAttributeList seq) (text: string) =
    let factory = decl.CreateElementFactory()
    let abstractDecl = factory.CreateTypeMember(text) :?> IAbstractMemberDeclaration

    // The compiler checks usages against the abstract member attributes and emits the default member ones.
    for attributeList in attributeLists do
        ModificationUtil.AddChildBefore(abstractDecl.AbstractKeyword, attributeList) |> ignore

    moveXmlDoc decl abstractDecl

    ModificationUtil.AddChildBefore(decl, abstractDecl)

let bindTypes (abstractDecl: IAbstractMemberDeclaration) (memberTypes: MemberTypes) =
    let constraintTypes = getTypeParameterConstraintTypes memberTypes.TypeParameters
    let paramTypes = memberTypes.ParameterGroups |> List.concat |> List.map snd

    let constraintTypeUsages =
        abstractDecl.Descendants<ITypeConstraint>().ToEnumerable()
        |> Seq.collect (fun typeConstraint -> typeConstraint.Children<ITypeUsage>())

    let signatureTypeUsages =
        abstractDecl.ReturnTypeInfo.Descendants<IParameterSignatureTypeUsage>().ToEnumerable()
        |> Seq.map _.TypeUsage

    let types = constraintTypes @ paramTypes @ [ memberTypes.ReturnType ]
    let typeUsages = Seq.append constraintTypeUsages signatureTypeUsages

    Seq.zip types typeUsages
    |> Seq.toList
    |> TypeAnnotationUtil.bindAnnotations

let makeSignatureVirtual (memberSig: IOverridableMemberDeclaration) =
    let signature = TreeRange(memberSig.NameIdentifier, memberSig.LastChild).GetText()
    let abstractSig = addAbstractMember memberSig memberSig.AttributeLists $"abstract {signature}"
    makePublic abstractSig
    makeDefault memberSig

let makeVirtual (decl: IOverridableMemberDeclaration) =
    if not (canMakeVirtual decl) then () else

    let fsMember = decl.DeclaredElement :?> IFSharpMember
    let signatures, implementations = getSignaturesAndImplementations fsMember

    match implementations with
    | [] -> List.iter makeSignatureVirtual signatures
    | implDecl :: _ ->

    let memberTypes = getPrettifiedMemberTypes implDecl
    let abstractMemberText = getAbstractMemberText implDecl memberTypes

    let attributeLists = implementations |> Seq.collect _.AttributeLists
    let abstractDecl = addAbstractMember implDecl attributeLists abstractMemberText

    List.iter makeDefault implementations
    List.iter makeSignatureVirtual signatures

    bindTypes abstractDecl memberTypes
