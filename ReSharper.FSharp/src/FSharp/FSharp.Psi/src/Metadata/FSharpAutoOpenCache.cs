using System;
using System.Collections.Generic;
using System.Linq;
using JetBrains.Annotations;
using JetBrains.Application.ContentModel;
using JetBrains.Application.Parts;
using JetBrains.Application.Progress;
using JetBrains.Diagnostics;
using JetBrains.Metadata.Access;
using JetBrains.Metadata.Access.ILReader;
using JetBrains.Metadata.Reader.API;
using JetBrains.ReSharper.Plugins.FSharp.Psi.Impl;
using JetBrains.ReSharper.Plugins.FSharp.Util;
using JetBrains.ReSharper.Psi;
using JetBrains.ReSharper.Psi.Caches;
using JetBrains.ReSharper.Psi.ExtensionsAPI.Caches2;
using JetBrains.ReSharper.Psi.Impl.Reflection2;
using JetBrains.ReSharper.Psi.Modules;
using JetBrains.Util;
using JetBrains.Util.DataStructures.Collections;

namespace JetBrains.ReSharper.Plugins.FSharp.Psi.Metadata
{
  [PsiComponent(Instantiation.DemandAnyThreadSafe)]
  public class FSharpAutoOpenCache : IAssemblyCache
  {
    private static readonly Utf8TypeName ourAutoOpenAttributeName = Utf8TypeName.FromClrTypeName(FSharpPredefinedType.AutoOpenAttrTypeName);

    private readonly IPsiAssemblyFileLoader myPsiAssemblyFileLoader;

    private readonly Dictionary<IPsiModule, ISet<string>> myAssemblyAutoOpenModules = new();
    private readonly OneToSetMap<string, TypePart> mySourceModuleToNestedAutoOpenModules = new();
    private readonly OneToSetMap<string, string> myCompiledModuleToNestedAutoOpenModules = new();

    public FSharpAutoOpenCache(IPsiAssemblyFileLoader psiAssemblyFileLoader, ISymbolCache symbolCache)
    {
      myPsiAssemblyFileLoader = psiAssemblyFileLoader;

      symbolCache.OnAfterTypePartAdded += AfterTypePartAdded;
      symbolCache.OnBeforeTypePartRemoved += BeforeTypePartRemoved;
    }

    public ISet<string> GetAutoOpenedModules([NotNull] IPsiModule psiModule) =>
      myAssemblyAutoOpenModules.TryGetValue(psiModule, EmptySet<string>.Instance);

    private static string GetQualifiedName(IClrDeclaredElement declaredElement) =>
      declaredElement switch
      {
        INamespace ns => ns.QualifiedName,
        ITypeElement typeElement => typeElement.GetClrName().FullName,
        _ => null
      };

    public IEnumerable<ITypeElement> GetAutoImportedElements([CanBeNull] string qualifiedName,
      ISymbolScope symbolScope)
    {
      if (qualifiedName == null)
        return EmptyList<ITypeElement>.Instance;

      var result = new HashSet<ITypeElement>();

      foreach (var part in mySourceModuleToNestedAutoOpenModules.GetReadOnlyValues(qualifiedName))
      {
        var typeElement = part.TypeElement;
        if (typeElement != null && typeElement.IsValid() && symbolScope.Contains(typeElement))
          result.Add(typeElement);
      }

      lock (this)
      {
        foreach (var compiledTypeName in myCompiledModuleToNestedAutoOpenModules.GetReadOnlyValues(qualifiedName))
          if (symbolScope.GetTypeElementByCLRName(compiledTypeName) is { } compiledTypeElement)
            result.Add(compiledTypeElement);
      }

      return result;
    }

    public IEnumerable<ITypeElement> GetAutoImportedElements([NotNull] IClrDeclaredElement declaredElement,
      ISymbolScope symbolScope)
    {
      var qualifiedName = GetQualifiedName(declaredElement);
      return GetAutoImportedElements(qualifiedName, symbolScope);
    }


    object ICache.Load(IProgressIndicator progress, bool enablePersistence) => null;

    void ICache.MergeLoaded(object data)
    {
    }

    void ICache.Save(IProgressIndicator progress, bool enablePersistence)
    {
    }

    private static bool IsApplicable(TypePart typePart) =>
      typePart.CanHaveAttribute(FSharpPredefinedType.AutoOpenAttrTypeName.ShortName);

    private IEnumerable<IClrDeclaredElement> GetSourceImportingParentModules([NotNull] TypeElement typeElement)
    {
      var containingType = typeElement.ContainingType;
      if (containingType == null)
      {
        yield return typeElement.GetContainingNamespace();
        yield break;
      }

      while (containingType != null)
      {
        yield return containingType;

        if (containingType.GetAccessType() == ModuleMembersAccessKind.AutoOpen)
        {
          containingType = containingType.GetContainingType();
          if (containingType == null)
            yield return typeElement.GetContainingNamespace();
        }

        else
          break;
      }
    }


    private void AfterTypePartAdded(TypePart addedTypePart)
    {
      if (ContentModelFork.IsCurrentlyForked)
        return;

      if (!IsApplicable(addedTypePart))
        return;

      var typeElement = addedTypePart.TypeElement;
      Assertion.AssertNotNull(typeElement);

      foreach (var parentModule in GetSourceImportingParentModules(typeElement))
        if (GetQualifiedName(parentModule) is { } qualifiedName)
          mySourceModuleToNestedAutoOpenModules.Add(qualifiedName, addedTypePart);
    }

    private void BeforeTypePartRemoved(TypePart removedTypePart)
    {
      if (ContentModelFork.IsCurrentlyForked)
        return;

      if (!IsApplicable(removedTypePart))
        return;

      var typeElement = removedTypePart.TypeElement;
      Assertion.AssertNotNull(typeElement);

      foreach (var parentModule in GetSourceImportingParentModules(typeElement))
        if (GetQualifiedName(parentModule) is { } qualifiedName)
          mySourceModuleToNestedAutoOpenModules.Remove(qualifiedName, removedTypePart);
    }

    private static bool IsApplicable(IMetadataAssembly metadataAssembly) =>
      metadataAssembly.ReferencedAssembliesNames.Any(assemblyName => assemblyName.IsFSharpCore()) ||
      metadataAssembly.AssemblyName.IsFSharpCore();

    private ISet<string> Build(IMetadataAssembly metadataAssembly)
    {
      if (!IsApplicable(metadataAssembly))
        return null;

      using var autoOpenTypes = PooledHashSet<MetadataToken>.GetInstance();
      var hasAssemblyAttribute = CollectAutoOpenOwners(metadataAssembly, autoOpenTypes);

      var modulesNames = new HashSet<string>();
      if (!hasAssemblyAttribute && autoOpenTypes.Count == 0)
        return modulesNames;

      // Few assemblies have an assembly-level attribute, for example FSharp.Core. The attribute objects decode its argument.
      if (hasAssemblyAttribute)
      {
        foreach (var autoOpenAttribute in metadataAssembly.GetCustomAttributes(FSharpPredefinedType.AutoOpenAttrTypeName.FullName))
        {
          var args = autoOpenAttribute.ConstructorArguments;
          if (args.Length != 1 || args[0].Value is not string moduleName)
            continue;

          modulesNames.Add(moduleName);
        }
      }

      // The same string for each type, as the type infos gave before
      using var typeNames = PooledDictionary<MetadataToken, string>.GetInstance();
      using var parentModuleNames = PooledList<KeyValuePair<string, string>>.GetInstance();

      var metadataAccess = metadataAssembly.MetadataAccess;
      foreach (var typeToken in autoOpenTypes)
      {
        var type = new MetadataTypeDefinition(metadataAccess, typeToken);
        var typeName = GetFullyQualifiedName(type, typeNames);
        modulesNames.Add(typeName);

        AddCompiledImportingParentModuleNames(type, typeName, autoOpenTypes, typeNames, parentModuleNames);
      }

      lock (this)
      {
        foreach (var parentModuleName in parentModuleNames)
          myCompiledModuleToNestedAutoOpenModules.Add(parentModuleName.Key, parentModuleName.Value);
      }

      return modulesNames;
    }

    // Collects the TypeDef rows with [AutoOpen], and gives true for an assembly with [AutoOpen]
    private static bool CollectAutoOpenOwners(IMetadataAssembly metadataAssembly, HashSet<MetadataToken> autoOpenTypes)
    {
      var metadataAccess = metadataAssembly.MetadataAccess;
      if (metadataAccess is not ILReaderMetadataAccess ilReaderMetadataAccess)
      {
        // Only Edit and Continue metadata has another access. It does not get to the assembly caches, but the attributes of each owner give the same owners.
        foreach (var typeToken in metadataAccess.GetTypeDefs())
        {
          if (metadataAccess.HasCustomAttribute(typeToken, ourAutoOpenAttributeName))
            autoOpenTypes.Add(typeToken);
        }

        return metadataAccess.HasCustomAttribute(metadataAssembly.Token, ourAutoOpenAttributeName);
      }

      using var autoOpenAttributes = PooledList<MetadataToken>.GetInstance();
      ilReaderMetadataAccess.CollectCustomAttributes(ourAutoOpenAttributeName, autoOpenAttributes);

      var hasAssemblyAttribute = false;
      foreach (var autoOpenAttribute in autoOpenAttributes)
      {
        var owner = metadataAccess.GetCustomAttributeProperties(autoOpenAttribute).Parent;
        if (owner.IsTypeDef && metadataAccess.IsInTable(owner))
          autoOpenTypes.Add(owner);
        else if (owner == metadataAssembly.Token)
          hasAssemblyAttribute = true;
      }

      return hasAssemblyAttribute;
    }

    private static void AddCompiledImportingParentModuleNames(in MetadataTypeDefinition type, string typeName,
      HashSet<MetadataToken> autoOpenTypes, Dictionary<MetadataToken, string> typeNames,
      List<KeyValuePair<string, string>> parentModuleNames)
    {
      if (!type.TryGetDeclaringType(out var containingType))
      {
        parentModuleNames.Add(new KeyValuePair<string, string>(type.NamespaceName, typeName));
        return;
      }

      // An open of the containing module imports an auto-opened module. When the containing module is auto-opened too, an open of its own container imports both.
      // A cycle of NestedClass rows is not valid. The depth limit stops the walk, as in MetadataTypeDefinition.
      for (var depth = 0; depth < MetadataTypeDefinition.MaxNestedTypeDepth; depth++)
      {
        parentModuleNames.Add(new KeyValuePair<string, string>(GetFullyQualifiedName(containingType, typeNames), typeName));

        if (!autoOpenTypes.Contains(containingType.Token))
          return;

        if (!containingType.TryGetDeclaringType(out var nextContainingType))
        {
          // The outermost type has the namespace of the nested types
          parentModuleNames.Add(new KeyValuePair<string, string>(containingType.NamespaceName, typeName));
          return;
        }

        containingType = nextContainingType;
      }
    }

    private static string GetFullyQualifiedName(in MetadataTypeDefinition type, Dictionary<MetadataToken, string> typeNames)
    {
      if (!typeNames.TryGetValue(type.Token, out var name))
      {
        name = type.GetFullyQualifiedName();
        typeNames.Add(type.Token, name);
      }

      return name;
    }

    bool IAssemblyCache.IsApplicable(IPsiAssembly assembly) => true;

    AssemblyCacheBuildParameters IAssemblyCache.GetBuildParameters(IPsiAssembly assembly)
    {
      return new AssemblyCacheBuildParameters(PsiAssemblyLoadOptions.LoadMetadataAssembly
                                              | PsiAssemblyLoadOptions.LoadMetadataAssemblyReferences);
    }

    object IAssemblyCache.Build(IPsiAssembly assembly, IMetadataAssembly metadataAssembly, IPsiAssemblyFile assemblyFile, object context)
    {
      if (metadataAssembly is null)
        return null;

      return Build(metadataAssembly);
    }

    void IAssemblyCache.Merge(IPsiAssembly assembly, object part, Func<bool> checkForTermination)
    {
      if (part is ISet<string> cache)
        myAssemblyAutoOpenModules.Add(assembly.PsiModule, cache);
    }

    void IAssemblyCache.Drop(IEnumerable<IPsiAssembly> assemblies)
    {
      foreach (var psiAssembly in assemblies)
        myAssemblyAutoOpenModules.Remove(psiAssembly.PsiModule);
    }
  }
}
