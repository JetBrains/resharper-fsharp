namespace JetBrains.ReSharper.Plugins.FSharp.Psi.Features.Intentions

open JetBrains.ReSharper.Feature.Services.ContextActions
open JetBrains.ReSharper.Plugins.FSharp.Psi.Services.Util
open JetBrains.ReSharper.Plugins.FSharp.Psi.Tree
open JetBrains.ReSharper.Resources.Shell

[<ContextAction(Name = "ToVirtual", GroupType = typeof<FSharpContextActions>,
                Description = "Makes member virtual by adding an abstract member with a default implementation")>]
type ToVirtualAction(dataProvider: FSharpContextActionDataProvider) =
    inherit FSharpContextActionBase(dataProvider)

    override x.Text = "To virtual"

    override x.IsAvailable _ =
        let memberDecl = dataProvider.GetSelectedElement<IOverridableMemberDeclaration>()
        isValid memberDecl &&

        (x.IsAtTreeNode(memberDecl.MemberKeyword) || x.IsAtTreeNode(memberDecl.NameIdentifier)) &&
        VirtualMemberUtil.canMakeVirtual memberDecl

    override x.ExecutePsiTransaction _ =
        let memberDecl = dataProvider.GetSelectedElement<IOverridableMemberDeclaration>()
        use writeCookie = WriteLockCookie.Create(memberDecl.IsPhysical())

        memberDecl.SetVirtual(true)
