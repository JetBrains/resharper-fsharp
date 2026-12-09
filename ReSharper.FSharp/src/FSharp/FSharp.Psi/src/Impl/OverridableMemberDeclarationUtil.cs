using System.Collections.Generic;
using System.Linq;
using JetBrains.Annotations;
using JetBrains.Metadata.Reader.API;
using JetBrains.ReSharper.Plugins.FSharp.Psi.Parsing;
using JetBrains.ReSharper.Plugins.FSharp.Psi.Tree;
using JetBrains.ReSharper.Psi;
using JetBrains.ReSharper.Psi.Tree;
using JetBrains.Util;

namespace JetBrains.ReSharper.Plugins.FSharp.Psi.Impl
{
  public static class OverridableMemberDeclarationUtil
  {
    public static bool IsOverride([NotNull] this IOverridableMemberDeclaration decl)
    {
      var tokenType = decl.MemberKeyword?.GetTokenType();
      if (tokenType == FSharpTokenType.OVERRIDE || tokenType == FSharpTokenType.DEFAULT)
        return true;
      
      if (tokenType == FSharpTokenType.MEMBER && InterfaceImplementationNavigator.GetByTypeMember(decl as IMemberDeclaration) != null)
        return true;

      return ObjExprNavigator.GetByMemberDeclaration(decl as IMemberDeclaration) != null;
    }

    public static void SetVirtual([NotNull] IOverridableMemberDeclaration decl, bool value)
    {
      // todo: remove the abstract member when false
      if (value)
        decl.GetFSharpModificationUtil().MakeVirtual(decl);
    }

    public static void RemoveInline([NotNull] this IOverridableMemberDeclaration decl)
    {
      var memberAndAccessorInlineKeywords =
        decl.Children<ITokenNode>().Where(token => token.GetTokenType() == FSharpTokenType.INLINE).ToList();

      foreach (var inlineKeyword in memberAndAccessorInlineKeywords)
        inlineKeyword.DeleteWithSpaceAfter();
    }

    public static bool IsInTypeExtension([NotNull] this IOverridableMemberDeclaration decl)
    {
      if (TypeExtensionDeclarationNavigator.GetByTypeMember(decl) != null)
        return true;

      var withKeyword = FSharpTypeDeclarationNavigator.GetByTypeMember(decl)?.WithKeyword;
      return withKeyword != null && withKeyword.RightSiblings().Contains(decl);
    }

    [NotNull]
    private static IList<IFSharpPattern> GetIndexParameterPatterns([NotNull] this IAccessorDeclaration accessorDecl)
    {
      var patterns = accessorDecl.ParameterPatterns;
      var indexPatterns = accessorDecl.Kind == AccessorKind.SETTER
        ? patterns.Take(patterns.Count - 1)
        : patterns.Where(pattern => pattern is not IUnitPat);

      return indexPatterns.ToList();
    }

    [NotNull]
    public static IEnumerable<IFSharpPattern> GetParameterPatterns([NotNull] this IOverridableMemberDeclaration decl)
    {
      var indexParameterPatterns =
        decl.AccessorDeclarationsEnumerable
          .Select(accessorDecl => accessorDecl.GetIndexParameterPatterns())
          .FirstOrDefault(patterns => patterns.Count > 0);

      if (indexParameterPatterns != null)
        return indexParameterPatterns;

      if (decl is IMemberDeclaration memberDecl)
        return memberDecl.ParameterPatterns;

      return EmptyList<IFSharpPattern>.Instance;
    }

    public static bool IsIndexer(this IMemberSignatureOrDeclaration decl) =>
      decl.SourceName == StandardMemberNames.DefaultIndexerName && decl.SourceName == decl.CompiledName;

    public static bool IsExplicitImplementation(this IOverridableMemberDeclaration memberDecl) =>
      InterfaceImplementationNavigator.GetByTypeMember(memberDecl) != null ||
      ObjExprNavigator.GetByMemberDeclaration(memberDecl) is {ArgExpression: null} ||
      ObjExprNavigator.GetByInterfaceMember(memberDecl) != null;
  }
}
