using JetBrains.Metadata.Access;
using JetBrains.ReSharper.Plugins.FSharp.Metadata;
using JetBrains.ReSharper.Plugins.FSharp.Psi.Impl.Cache2.Compiled;
using JetBrains.ReSharper.Psi.Impl.Reflection2;
using JetBrains.ReSharper.Psi.Impl.reflection2.elements.Compiled;

namespace JetBrains.ReSharper.Plugins.FSharp.Psi.Metadata
{
  public class FSharpReflectionElementPropertiesProvider(FSharpMetadata metadata) : ReflectionElementPropertiesProvider
  {
    public FSharpMetadata Metadata { get; } = metadata;

    public override CompiledTypeElementFactory ClassProperties { get; } = new FSharpCompiledClassFactory(metadata);
    public override CompiledTypeElementFactory DelegateProperties { get; } = new FSharpCompiledDelegateFactory(metadata);
    public override CompiledTypeElementFactory EnumProperties { get; } = new FSharpCompiledEnumFactory(metadata);
    public override CompiledTypeElementFactory InterfaceProperties { get; } = new FSharpCompiledInterfaceFactory(metadata);
    public override CompiledTypeElementFactory StructProperties { get; } = new FSharpCompiledStructFactory(metadata);

    public class FSharpCompiledClassFactory(FSharpMetadata metadata) : ClassFactory
    {
      public FSharpMetadata Metadata { get; } = metadata;

      public override CompiledTypeElement Create(ICompiledEntity parent, IReflectionBuilder builder,
        in MetadataTypeDefinition typeDefinition)
      {
        if (Metadata.EntitiesByName.TryGetValue(typeDefinition.GetFullyQualifiedName(), out var entity) &&
            entity.Representation is FSharpCompiledTypeRepresentation.Module moduleRepresentation)
          return new FSharpCompiledModule(moduleRepresentation, entity, parent, builder, typeDefinition);

        return new FSharpCompiledClass(entity, parent, builder, typeDefinition);
      }
    }

    public class FSharpCompiledStructFactory(FSharpMetadata metadata) : StructFactory
    {
      public FSharpMetadata Metadata { get; } = metadata;

      public override CompiledTypeElement Create(ICompiledEntity parent, IReflectionBuilder builder, in MetadataTypeDefinition typeDefinition)
      {
        Metadata.EntitiesByName.TryGetValue(typeDefinition.GetFullyQualifiedName(), out var entity);
        return new FSharpCompiledStruct(entity, parent, builder, typeDefinition);
      }
    }

    public class FSharpCompiledInterfaceFactory(FSharpMetadata metadata) : InterfaceFactory
    {
      public FSharpMetadata Metadata { get; } = metadata;

      public override CompiledTypeElement Create(ICompiledEntity parent, IReflectionBuilder builder,
        in MetadataTypeDefinition typeDefinition)
      {
        Metadata.EntitiesByName.TryGetValue(typeDefinition.GetFullyQualifiedName(), out var entity);
        return new FSharpCompiledInterface(entity, parent, builder, typeDefinition);
      }
    }

    public class FSharpCompiledEnumFactory(FSharpMetadata metadata) : InterfaceFactory
    {
      public FSharpMetadata Metadata { get; } = metadata;

      public override CompiledTypeElement Create(ICompiledEntity parent, IReflectionBuilder builder,
        in MetadataTypeDefinition typeDefinition)
      {
        Metadata.EntitiesByName.TryGetValue(typeDefinition.GetFullyQualifiedName(), out var entity);
        return new FSharpCompiledEnum(entity, parent, builder, typeDefinition);
      }
    }

    public class FSharpCompiledDelegateFactory(FSharpMetadata metadata) : InterfaceFactory
    {
      public FSharpMetadata Metadata { get; } = metadata;

      public override CompiledTypeElement Create(ICompiledEntity parent, IReflectionBuilder builder, in MetadataTypeDefinition typeDefinition)
      {
        Metadata.EntitiesByName.TryGetValue(typeDefinition.GetFullyQualifiedName(), out var entity);
        return new FSharpCompiledDelegate(entity, parent, builder, typeDefinition);
      }
    }
  }
}
