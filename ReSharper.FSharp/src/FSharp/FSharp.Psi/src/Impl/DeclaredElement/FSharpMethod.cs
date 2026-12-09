using JetBrains.Annotations;
using JetBrains.ReSharper.Plugins.FSharp.Psi.Impl.Tree;
using JetBrains.ReSharper.Plugins.FSharp.Psi.Tree;
using JetBrains.ReSharper.Psi;
using JetBrains.ReSharper.Psi.Tree;

namespace JetBrains.ReSharper.Plugins.FSharp.Psi.Impl.DeclaredElement
{
  internal class FSharpMethod<TDeclaration>([NotNull] ITypeMemberDeclaration declaration)
    : FSharpMethodBase<TDeclaration>(declaration), IFSharpMethod
    where TDeclaration : IFSharpDeclaration, IModifiersOwnerDeclaration, ITypeMemberDeclaration
  {
    public override bool IsStatic => GetContainingType() is IFSharpModule || base.IsStatic;
  }

  internal class FSharpTypePrivateMethod([NotNull] ITypeMemberDeclaration declaration)
    : FSharpMethodBase<FSharpProperTypeMemberDeclarationBase>(declaration), ITypePrivateMember,
      ITopLevelPatternDeclaredElement
  {
    public override AccessRights GetAccessRights() => AccessRights.INTERNAL;

    public override bool IsStatic =>
      GetDeclaration() is { IsStatic: true };

    public override DeclaredElementType FSharpElementType => FSharpDeclaredElementType.Function;
  }
}
