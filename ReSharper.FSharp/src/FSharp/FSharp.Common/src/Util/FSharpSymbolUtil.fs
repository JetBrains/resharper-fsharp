[<AutoOpen; Extension>]
module JetBrains.ReSharper.Plugins.FSharp.Util.FSharpSymbolUtil

open System.Collections.Generic
open System.Text
open FSharp.Compiler.Symbols
open JetBrains.Application.UI.Icons.ComposedIcons
open JetBrains.Diagnostics
open JetBrains.ReSharper.Plugins.FSharp
open JetBrains.ReSharper.Psi.Resources
open JetBrains.UI.Icons
open JetBrains.Util
open JetBrains.Util.Logging

[<Extension; CompiledName("IsRefCell")>]
let isRefCell (mfv: FSharpMemberOrFunctionOrValue) =
    try mfv.IsRefCell
    with e ->
        Logger.LogMessage(LoggingLevel.WARN, "FSharpSymbolUtil.isRefCell fail: {0}", mfv)
        Logger.LogExceptionSilently(e)
        false

[<Extension; CompiledName("IsValCompiledAsMethod")>]
let isValCompiledAsMethod (mfv: FSharpMemberOrFunctionOrValue) =
    try mfv.IsValCompiledAsMethod
    with e ->
        Logger.LogMessage(LoggingLevel.WARN, "FSharpSymbolUtil.isValCompiledAsMethod fail: {0}", mfv)
        Logger.LogExceptionSilently(e)
        false

let isEnumMember (field: FSharpField) =
    match field.DeclaringEntity with
    | Some entity -> entity.IsEnum
    | _ -> false

let isObsolete (symbol: FSharpSymbol) =
    isNotNull symbol && symbol.ObsoleteDiagnosticInfo.IsSome

let getParameterType (param: FSharpParameter) =
    if param.IsOptionalArg then param.Type.GenericArguments[0] else param.Type

let rec getTypeParameters (fcsType: FSharpType) : FSharpGenericParameter list =
    if fcsType.IsGenericParameter then [ fcsType.GenericParameter ] else

    // todo: a measure without a type definition, e.g. `m ^ 2`, doesn't provide its arguments
    if fcsType.IsMeasureType && not fcsType.HasTypeDefinition then [] else

    fcsType.GenericArguments |> Seq.collect getTypeParameters |> Seq.toList

let getNonEmptyParameterGroups (mfv: FSharpMemberOrFunctionOrValue) =
    mfv.CurriedParameterGroups
    |> Seq.map Seq.toList
    |> Seq.filter (not << List.isEmpty)
    |> Seq.toList

let formatMfv addParameterNames (displayContext: FSharpDisplayContext) (mfv: FSharpMemberOrFunctionOrValue) =
    let append (stringBuilder: StringBuilder) (s: string) =
        stringBuilder.Append(s) |> ignore

    let returnTypeStr = mfv.ReturnParameter.Type.Format(displayContext)

    if mfv.IsPropertyGetterMethod then returnTypeStr else

    let paramGroups = mfv.CurriedParameterGroups
    if paramGroups.IsEmpty() then returnTypeStr else
    if paramGroups.Count = 1 && paramGroups[0].IsEmpty() && mfv.IsMember then "unit -> " + returnTypeStr else

    let builder = StringBuilder()
    let isSingleGroup = paramGroups.Count = 1

    for group in paramGroups do
        let addTupleParens = not isSingleGroup && group.Count > 1
        if addTupleParens then append builder "("

        let mutable isFirstParam = true
        for param in group do
            if not isFirstParam then append builder " * "

            let fcsType =
                if addParameterNames then
                    match param.Name with
                    | Some name ->
                        let prefix = if param.IsOptionalArg then "?" else ""
                        append builder (prefix + $"{name}: ")
                        getParameterType param
                    | _ -> param.Type
                else param.Type

            let addParens =
                fcsType.IsFunctionType ||
                fcsType.IsTupleType && group.Count > 1

            if addParens then append builder "("
            append builder (fcsType.Format(displayContext))
            if addParens then append builder ")"

            isFirstParam <- false

        if addTupleParens then append builder ")"
        append builder " -> "

    append builder returnTypeStr
    builder.ToString()

let getConstraintTypes (typeConstraint: FSharpGenericParameterConstraint) =
    if typeConstraint.IsCoercesToConstraint then [ typeConstraint.CoercesToTarget ]
    elif typeConstraint.IsEnumConstraint then [ typeConstraint.EnumConstraintTarget ]
    elif typeConstraint.IsDelegateConstraint then
        let delegateData = typeConstraint.DelegateConstraintData
        [ delegateData.DelegateTupledArgumentType; delegateData.DelegateReturnType ]
    else []

let getTypeParameterConstraintTypes (typeParameters: FSharpGenericParameter list) =
    typeParameters
    |> Seq.collect _.Constraints
    |> Seq.collect getConstraintTypes
    |> Seq.toList

let tryGetConstraintText (displayContext: FSharpDisplayContext) (typeParameter: FSharpGenericParameter)
        (typeConstraint: FSharpGenericParameterConstraint) =
    let name = $"'{typeParameter.Name}"
    let typeTexts = getConstraintTypes typeConstraint |> List.map _.Format(displayContext)

    if typeConstraint.IsCoercesToConstraint then Some $"{name} :> {typeTexts[0]}"
    elif typeConstraint.IsEnumConstraint then Some $"{name}: enum<{typeTexts[0]}>"
    elif typeConstraint.IsDelegateConstraint then Some $"{name}: delegate<{typeTexts[0]}, {typeTexts[1]}>"
    elif typeConstraint.IsEqualityConstraint then Some $"{name}: equality"
    elif typeConstraint.IsComparisonConstraint then Some $"{name}: comparison"
    elif typeConstraint.IsSupportsNullConstraint then Some $"{name}: null"
    elif typeConstraint.IsNotSupportsNullConstraint then Some $"{name}: not null"
    elif typeConstraint.IsNonNullableValueTypeConstraint then Some $"{name}: struct"
    elif typeConstraint.IsReferenceTypeConstraint then Some $"{name}: not struct"
    elif typeConstraint.IsUnmanagedConstraint then Some $"{name}: unmanaged"
    elif typeConstraint.IsRequiresDefaultConstructorConstraint then Some $"{name}: (new: unit -> {name})"
    else None

let tryGetConstraintTexts (displayContext: FSharpDisplayContext) (typeParameters: FSharpGenericParameter list) =
    typeParameters
    |> List.collect (fun typeParameter ->
        typeParameter.Constraints
        |> Seq.map (tryGetConstraintText displayContext typeParameter)
        |> Seq.toList)

let getTypeParameterText (typeParameter: FSharpGenericParameter) =
    let measureAttribute = if typeParameter.IsMeasure then "[<Measure>] " else ""
    $"{measureAttribute}'{typeParameter.Name}"

let getTypeParameterListText (typeParameters: FSharpGenericParameter list) (constraints: string list) =
    let typeParametersText = typeParameters |> List.map getTypeParameterText |> String.concat ", "
    let constraintsClause = if constraints.IsEmpty then "" else " when " + String.concat " and " constraints
    $"<{typeParametersText}{constraintsClause}>"

[<CompiledName("GetReturnType")>]
let getReturnType (symbol: FSharpSymbol) =
    match symbol with
    | :? FSharpMemberOrFunctionOrValue as mfv -> Some mfv.ReturnParameter.Type
    | :? FSharpField as field -> Some field.FieldType
    | :? FSharpParameter as param -> Some param.Type
    | :? FSharpUnionCase as case -> Some case.ReturnType
    | _ -> None

// todo: union cases
let tryGetFunctionType (symbol: FSharpSymbol) =
    match symbol with
    | :? FSharpMemberOrFunctionOrValue as mfv -> Some mfv.FullType
    | :? FSharpField as field -> Some field.FieldType
    | :? FSharpParameter as param -> Some param.Type
    | _ -> None

let addAccessibility (iconId: IconId) (accessibility: FSharpAccessibility) =
    if accessibility.IsPublic then iconId else
    if accessibility.IsInternal then compose iconId PsiSymbolsThemedIcons.ModifiersInternal.Id else
    if accessibility.IsPrivate then compose iconId PsiSymbolsThemedIcons.ModifiersPrivate.Id else
    compose iconId PsiSymbolsThemedIcons.ModifiersProtected.Id

let staticProperty = compose PsiSymbolsThemedIcons.Property.Id PsiSymbolsThemedIcons.ModifiersStatic.Id
let staticMethod   = compose PsiSymbolsThemedIcons.Method.Id   PsiSymbolsThemedIcons.ModifiersStatic.Id

let rec getIconId (symbol: FSharpSymbol) =
    match symbol with
    | :? FSharpEntity as entity ->
        if entity.IsNamespace then PsiSymbolsThemedIcons.Namespace.Id else

        let baseIcon =
            if entity.IsClass || entity.IsFSharpRecord
            then PsiSymbolsThemedIcons.Class.Id else

            if entity.IsFSharpModule then FSharpIcons.FSharpModule.Id else

            if entity.IsInterface then PsiSymbolsThemedIcons.Interface.Id else
            if entity.IsValueType then PsiSymbolsThemedIcons.Struct.Id else
            if entity.IsFSharpUnion || entity.IsEnum then PsiSymbolsThemedIcons.Enum.Id else
            if entity.IsDelegate then PsiSymbolsThemedIcons.Delegate.Id else

            let isTypeAbbr (entity: FSharpEntity) =
                entity.IsFSharpAbbreviation && entity.AbbreviatedType.HasTypeDefinition

            if not (isTypeAbbr entity) then PsiSymbolsThemedIcons.Class.Id else

            let mutable abbrEntity = entity
            while isTypeAbbr abbrEntity do
                abbrEntity <- abbrEntity.AbbreviatedType.TypeDefinition

            getIconId abbrEntity

        addAccessibility baseIcon entity.Accessibility

    | :? FSharpMemberOrFunctionOrValue as mfv ->
        let accessibility = mfv.Accessibility
        let isModuleValueOrMember = mfv.IsModuleValueOrMember
        let isMember = mfv.IsMember
        let isProperty = mfv.IsProperty
        let isCtor = mfv.IsConstructor

        if mfv.LiteralValue.IsSome then PsiSymbolsThemedIcons.Const.Id else

        if isModuleValueOrMember && not isMember && accessibility.IsPublic then
            if isValCompiledAsMethod mfv then staticMethod else staticProperty
        else

        let baseIcon =
            if not isModuleValueOrMember then PsiSymbolsThemedIcons.Variable.Id else

            if mfv.IsEvent then PsiSymbolsThemedIcons.Event.Id else
            if mfv.IsExtensionMember then PsiSymbolsThemedIcons.ExtensionMethod.Id else

            if isMember then
                if isProperty then PsiSymbolsThemedIcons.Property.Id else
                if isCtor then PsiSymbolsThemedIcons.Constructor.Id else
                PsiSymbolsThemedIcons.Method.Id

            else PsiSymbolsThemedIcons.Variable.Id

        let iconId =
            let readWriteModifier =
                if isProperty then
                    if mfv.HasSetterMethod then
                        if mfv.HasGetterMethod then PsiSymbolsThemedIcons.ModifiersReadWrite.Id else
                        PsiSymbolsThemedIcons.ModifiersWrite.Id
                    else
                        if mfv.HasGetterMethod then PsiSymbolsThemedIcons.ModifiersRead.Id else null

                else if mfv.IsMutable || isRefCell mfv then PsiSymbolsThemedIcons.ModifiersWrite.Id
                else null

            if isNull readWriteModifier then baseIcon
            else compose baseIcon readWriteModifier

        let iconId =
            if not isModuleValueOrMember || isCtor || mfv.IsInstanceMember then iconId
            else CompositeIconId.Compose(iconId, PsiSymbolsThemedIcons.ModifiersStatic.Id)

        addAccessibility iconId accessibility

    | :? FSharpField as field ->
        match field.DeclaringEntity with
        | Some entity when entity.IsEnum -> PsiSymbolsThemedIcons.EnumMember.Id
        | _ ->

        let iconId =
            let iconId = PsiSymbolsThemedIcons.Field.Id
            if field.IsStatic then compose iconId PsiSymbolsThemedIcons.ModifiersStatic.Id else iconId
        addAccessibility iconId field.Accessibility

    | :? FSharpUnionCase -> PsiSymbolsThemedIcons.EnumMember.Id
    | :? FSharpParameter -> PsiSymbolsThemedIcons.Parameter.Id
    | :? FSharpActivePatternCase -> PsiSymbolsThemedIcons.Method.Id
    | :? FSharpGenericParameter
    | :? FSharpStaticParameter -> PsiSymbolsThemedIcons.Typeparameter.Id
    | _ -> null


[<Extension; CompiledName("PatternName")>]
let patternName (pattern: FSharpActivePatternGroup) =
    match pattern.Name with
    | Some name -> name
    | _ ->

    let joinedNames = String.concat "|" pattern.Names
    let wildCase = if pattern.IsTotal then "|" else "_|"
    "|" + joinedNames + wildCase

[<Extension; CompiledName("GetAbbreviatedEntity")>]
let rec getAbbreviatedEntity (entity: FSharpEntity) =
    if entity.IsFSharpAbbreviation && entity.AbbreviatedType.HasTypeDefinition then
        getAbbreviatedEntity entity.AbbreviatedType.TypeDefinition
    else
        entity

[<Extension; CompiledName("GetAbbreviatedType")>]
let rec getAbbreviatedType (fcsType: FSharpType) =
    if isNotNull fcsType && fcsType.IsAbbreviation then
        getAbbreviatedType fcsType.AbbreviatedType
    else
        fcsType

let tryGetAbbreviatedTypeEntity (fcsType: FSharpType) =
    let abbreviatedType = getAbbreviatedType fcsType
    if abbreviatedType.HasTypeDefinition then
        Some abbreviatedType.TypeDefinition
    else
        None

let rec getSettableMembers (fcsType: FSharpType) : FSharpSymbol list =
    match tryGetAbbreviatedTypeEntity fcsType with
    | None -> []
    | Some entity ->

    let properties =
        entity.MembersFunctionsAndValues
        |> Seq.filter (fun mfv -> mfv.IsProperty && mfv.HasSetterMethod && mfv.IsInstanceMember)
        |> Seq.map (fun mfv -> mfv :> FSharpSymbol)

    let fields =
        entity.FSharpFields
        |> Seq.filter (fun field -> field.IsMutable && not field.IsStatic && not field.IsCompilerGenerated)
        |> Seq.map (fun field -> field :> FSharpSymbol)

    let inheritedMembers =
        match entity.BaseType with
        | Some baseType -> getSettableMembers baseType
        | None -> []

    [ yield! properties
      yield! fields
      yield! inheritedMembers ]

let canHaveNamedArguments (mfv: FSharpMemberOrFunctionOrValue) =
    mfv.IsMember && mfv.CurriedParameterGroups.Count = 1 &&
    not (mfv.Attributes.HasAttributeInstance(FSharpPredefinedType.customOperationAttrTypeName))

let acceptsUnnamedArgs (parameters: IList<FSharpParameter>) (unnamedArgCount: int) =
    let parameterCount = if parameters.Count = 1 && parameters[0].Type.IsUnitType then 0 else parameters.Count
    unnamedArgCount <= parameterCount || parameterCount > 0 && parameters[parameterCount - 1].IsParamArrayArg

let (|FieldsOwner|_|) (fcsSymbol: FSharpSymbol) =
    match fcsSymbol with
    | :? FSharpUnionCase as fcsUnionCase -> Some fcsUnionCase.Fields
    | :? FSharpEntity as entity when entity.IsFSharpExceptionDeclaration -> Some entity.FSharpFields
    | _ -> None

let getFieldNamedArgs (fields: IList<FSharpField>) (argNames: string[]) =
    let isEqualityArg index =
        let name = argNames[index]
        index < fields.Count &&
        not (fields |> Seq.exists (fun field -> field.DisplayNameCore = name)) &&

        let fieldType = fields[index].FieldType
        fieldType.IsBooleanType || fieldType.IsGenericParameter

    let positionalCount =
        Seq.init argNames.Length id
        |> Seq.takeWhile (fun index -> isNull argNames[index] || isEqualityArg index)
        |> Seq.length

    argNames |> Array.mapi (fun index name -> if index < positionalCount then null else name)

[<Extension; CompiledName("HasMeasureParameter")>]
let hasMeasureParameter(entity: FSharpEntity) =
    entity.GenericParameters.Count > 0 && entity.GenericParameters[0].IsMeasure;

type FSharpActivePatternGroup with
    member x.PatternName = patternName x


type FcsEntityInstance =
    { Entity: FSharpEntity
      Substitution: (FSharpGenericParameter * FSharpType) list }

    member this.FcsType =
        this.Entity.AsType().Instantiate(this.Substitution)

    override x.ToString() = x.Entity.ToString()

module FcsEntityInstance =
    let create fcsType =
        let fcsType = getAbbreviatedType fcsType
        if isNull fcsType || not fcsType.HasTypeDefinition then Unchecked.defaultof<_> else

        let fcsEntity = fcsType.TypeDefinition
        let substitution = Seq.zip fcsEntity.GenericParameters fcsType.GenericArguments |> Seq.toList

        { Entity = fcsEntity
          Substitution = substitution }

    [<CompiledName("OfEntity")>]
    let ofEntity (fcsEntity: FSharpEntity) =
        { Entity = fcsEntity
          Substitution = Seq.zip fcsEntity.GenericParameters fcsEntity.GenericArguments |> Seq.toList }


type FcsMfvInstance =
    { Mfv: FSharpMemberOrFunctionOrValue
      DisplayContext: FSharpDisplayContext
      Substitution: (FSharpGenericParameter * FSharpType) list }

    override x.ToString() = x.Mfv.ToString()

module FcsMfvInstance =
    let create mfv displayContext substitution =
        { Mfv = mfv
          Substitution = substitution
          DisplayContext = displayContext }
