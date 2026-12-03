// Role: Serializes file asset mutations with publication commits for the same durable Sample partition.
using System.Collections.Concurrent;
namespace NbJewel.Api.Repositories;
public static class ItemAssetFileGate
{
    private static readonly ConcurrentDictionary<string,SemaphoreSlim> Gates=new(StringComparer.Ordinal);
    public static FileStream Lock(string path)
    {
        Directory.CreateDirectory(path);
        return new FileStream(Path.Combine(path, "publication-assets.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }
    public static SemaphoreSlim For(string path) => Gates.GetOrAdd(Path.GetFullPath(path),_=>new(1,1));
}
