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
