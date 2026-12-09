using System;
using System.Linq;
using FSharp.Compiler.Symbols;
using JetBrains.Annotations;
using JetBrains.ReSharper.Plugins.FSharp.Psi.Impl.DeclaredElement;
using JetBrains.ReSharper.Plugins.FSharp.Psi.Tree;
using JetBrains.ReSharper.Psi;
using JetBrains.Util;
using Range = FSharp.Compiler.Text.Range;

namespace JetBrains.ReSharper.Plugins.FSharp.Psi.Impl.Tree
{
  internal partial class AccessorDeclaration
  {
    public override IFSharpIdentifier NameIdentifier => (IFSharpIdentifier) Identifier;

    // CompiledName is ignored for accessors.
    protected override string DeclaredElementName => AccessorName + "_" + OwnerMember.SourceName;

    public override string CompiledName => DeclaredElementName;
    public override string SourceName => DeclaredElementName;
    public string AccessorName => NameIdentifier.GetSourceName();

    public override FSharpSymbol GetFcsSymbol()
    {
      var mfv = OwnerMember?.GetFcsSymbol() as FSharpMemberOrFunctionOrValue;
      var members = mfv?.DeclaringEntity?.Value.MembersFunctionsAndValues;
      if (members == null) return null;

      var range = TryGetMfvDeclarationLocation(mfv);
      var matchingMembers = members.Where(m => m.LogicalName == CompiledName).ToList();
      if (matchingMembers.IsEmpty())
        return mfv;

      if (matchingMembers.Count == 1)
        return matchingMembers[0];

      return matchingMembers.FirstOrDefault(m => TryGetMfvDeclarationLocation(m).Equals(range)) ??
             matchingMembers.FirstOrDefault();

      Range? TryGetMfvDeclarationLocation(FSharpMemberOrFunctionOrValue m)
      {
        try
        {
          return m.DeclarationLocation;
        }
        catch (Exception)
        {
          return null;
        }
      }
    }

    protected override IDeclaredElement CreateDeclaredElement() => CreateDeclaredElement(GetFcsSymbol());

    protected override IDeclaredElement CreateDeclaredElement([CanBeNull] FSharpSymbol fcsSymbol) =>
      fcsSymbol is FSharpMemberOrFunctionOrValue mfv && (mfv.IsPropertyGetterMethod || mfv.IsPropertySetterMethod)
        ? new FSharpIndexedAccessor(this)
        : null;

    public IMemberSignatureOrDeclaration OwnerMember =>
      MemberSignatureOrDeclarationNavigator.GetByAccessorDeclaration(this);

    public override AccessRights GetAccessRights() => FSharpModifiersUtil.GetAccessRights(AccessModifier);

    public override void SetAccessRights(AccessRights rights) =>
      FSharpModifiersUtil.SetAccessRights(AccessModifier, rights);

    public AccessorKind Kind =>
      AccessorName switch
      {
        "get" => AccessorKind.GETTER,
        "set" => AccessorKind.SETTER,
        _ => AccessorKind.UNKNOWN
      };

    public bool IsIndexerLike =>
      !IsImplicit &&
      (Kind == AccessorKind.GETTER && !(ParameterPatternsEnumerable.SingleItem.IgnoreInnerParens() is IUnitPat) ||
       Kind == AccessorKind.SETTER && ParameterPatternsEnumerable.Count() > 1);

    public bool IsImplicit => 
      ParametersDeclarationsEnumerable.IsEmpty() && EqualsToken == null;
  }
}
