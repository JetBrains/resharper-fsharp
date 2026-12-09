using System.Collections.Generic;
using System.Linq;
using JetBrains.Annotations;
using JetBrains.ReSharper.Plugins.FSharp.Psi.Tree;
using JetBrains.ReSharper.Psi;
using JetBrains.ReSharper.Psi.Tree;

namespace JetBrains.ReSharper.Plugins.FSharp.Psi.Impl.DeclaredElement
{
  internal abstract class FSharpTypeParametersOwnerBase<TDeclaration>([NotNull] ITypeMemberDeclaration declaration)
    : FSharpFunctionBase<TDeclaration>(declaration)
    where TDeclaration : IFSharpDeclaration, IModifiersOwnerDeclaration, ITypeMemberDeclaration
  {
    public override IList<ITypeParameter> AllTypeParameters =>
      base.AllTypeParameters.Concat(TypeParameters).ToList();

    public override IList<ITypeParameter> TypeParameters => FSharpTypeParameterOfMethod.CreateTypeParameters(this);
    public int TypeParametersCount => TypeParameters.Count; // todo: optimize?
  }
}
