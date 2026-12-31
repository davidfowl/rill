using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace RaceDetector;

/// <summary>Finds source lines in portable PDBs, next to an assembly or inside it.</summary>
sealed class Symbols
{
    readonly Dictionary<string, MetadataReader?> readers = [];

    public string? Line(Frame frame)
    {
        if (!readers.TryGetValue(frame.Module, out var reader)) readers[frame.Module] = reader = Open(frame.Module);
        if (reader is null) return null;
        try
        {
            var method = reader.GetMethodDebugInformation(((MethodDefinitionHandle)MetadataTokens.EntityHandle(frame.Token)).ToDebugInformationHandle());
            SequencePoint? found = null;
            foreach (var point in method.GetSequencePoints())
            {
                if (point.Offset > frame.Offset && found is not null) break;
                if (!point.IsHidden) found = point;
            }
            return found is { } p ? $"{reader.GetString(reader.GetDocument(p.Document).Name)}:{p.StartLine}" : null;
        }
        catch (Exception e) when (e is BadImageFormatException or ArgumentOutOfRangeException) { return null; }
    }

    /// <summary>The name of a local variable, or null if it's one that the compiler made.</summary>
    public string? Local(LockName name)
    {
        if (!readers.TryGetValue(name.Module, out var reader)) readers[name.Module] = reader = Open(name.Module);
        if (reader is null) return null;
        try
        {
            foreach (var handle in reader.GetLocalScopes(((MethodDefinitionHandle)MetadataTokens.EntityHandle(name.Method)).ToDebugInformationHandle()))
            {
                var scope = reader.GetLocalScope(handle);
                if (name.Offset < scope.StartOffset || name.Offset >= scope.EndOffset) continue;
                foreach (var variable in scope.GetLocalVariables())
                {
                    var local = reader.GetLocalVariable(variable);
                    if (local.Index == name.Local && (local.Attributes & LocalVariableAttributes.DebuggerHidden) == 0) return reader.GetString(local.Name);
                }
            }
        }
        catch (Exception e) when (e is BadImageFormatException or ArgumentOutOfRangeException) { }
        return null;
    }

    static MetadataReader? Open(string path)
    {
        try
        {
            // Kept open: the reader points into them.
            var image = new PEReader(File.OpenRead(path));
            return image.TryOpenAssociatedPortablePdb(path, p => File.Exists(p) ? File.OpenRead(p) : null, out var provider, out _)
                ? provider!.GetMetadataReader() : null;
        }
        catch (Exception e) when (e is IOException or BadImageFormatException or UnauthorizedAccessException) { return null; }
    }
}
