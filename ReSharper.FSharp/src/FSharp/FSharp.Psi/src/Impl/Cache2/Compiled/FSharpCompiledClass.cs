using JetBrains.Annotations;
using JetBrains.Metadata.Access;
using JetBrains.ReSharper.Plugins.FSharp.Metadata;
using JetBrains.ReSharper.Psi.Impl.Reflection2;

namespace JetBrains.ReSharper.Plugins.FSharp.Psi.Impl.Cache2.Compiled
{
  public class FSharpCompiledClass : FSharpCompiledClassBase
  {
    public FSharpCompiledClass([CanBeNull] FSharpMetadataEntity entity, [NotNull] ICompiledEntity parent,
      [NotNull] IReflectionBuilder builder, MetadataTypeDefinition typeDefinition) : base(entity, parent, builder, typeDefinition)
    {
    }
  }
}
