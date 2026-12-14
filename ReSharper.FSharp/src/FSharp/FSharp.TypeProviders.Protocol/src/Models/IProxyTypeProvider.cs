using System;
using JetBrains.Annotations;
using JetBrains.ProjectModel;
using JetBrains.ReSharper.Psi.Modules;
using Microsoft.FSharp.Core.CompilerServices;
using static FSharp.Compiler.TypeProviders;

namespace JetBrains.ReSharper.Plugins.FSharp.TypeProviders.Protocol.Models
{
  public interface IProxyTypeProvider : ITypeProvider, ITypeProvider2, IRdProvidedEntity
  {
    ProvidedExpr GetInvokerExpression(ProvidedMethodBase methodBase, ProvidedVar[] paramExprs);
    string GetDisplayName(bool fullName);

    IPsiModule[] PsiModules { get; }

    /// Before the proxy type provider receives the invalidation signal,
    /// the out-of-process caches and type provider will already be invalidated
    void OnInvalidate();

    bool IsGenerative { get; set; }
    event EventHandler ContainsGenerativeTypes;
    void DisposeProxy();
    event EventHandler Disposed;
    event EventHandler<IProxyTypeProvider> Invalidated;
  }
  
  public static class IProxyTypeProviderExtensions
  {
    extension(IProxyTypeProvider typeProvider)
    {
      /// Can be null if a type provider instantiated from F# script 
      [CanBeNull]
      public IPsiModule ProjectPsiModule
      {
        get
        {
          if (typeProvider.PsiModules is [var psiModule] && psiModule.ContainingProjectModule is IProject) 
            return psiModule;

          return null;
        }
      } 
    }
  }
}
