using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using OpenSimGateway.Application.Assets;

namespace OpenSimGateway.Infrastructure.Assets;

/// <summary>
/// Disk tabanlı GLB önbelleği (PHASE-07 §6): assetId başına tek dosya,
/// TTL dosya yazım zamanından hesaplanır. Bellek-içi isabet haritası disk
/// erişimini azaltır; tampon üst sınırı bellek sızıntısını önler.
/// </summary>
public sealed class DiskAssetCache(IOptions<AssetOptions> options) : IAssetCache, IDisposable
{
    private readonly ConcurrentDictionary<string, byte[]> _memory = new();
    private readonly object _gate = new();
    private bool _disposed;

    private string DirectoryPath =>
        options.Value.CacheDirectory ?? Path.Combine(Path.GetTempPath(), "opensim-gateway-assets");

    public bool TryGet(Guid assetId, out byte[] content)
    {
        content = [];

        if (_memory.TryGetValue(assetId.ToString("n"), out var cached))
        {
            content = cached;
            return true;
        }

        var path = FilePath(assetId);
        if (!File.Exists(path))
        {
            return false;
        }

        if (IsExpired(path))
        {
            TryDelete(path);
            return false;
        }

        try
        {
            var bytes = File.ReadAllBytes(path);
            Remember(assetId, bytes);
            content = bytes;
            return true;
        }
        catch (IOException)
        {
            // Okuma yarışı (aynı anda yazılan dosya) — cache isabetsiz sayılır.
            return false;
        }
    }

    public void Put(Guid assetId, byte[] content)
    {
        if (content.Length > options.Value.MaxGlbBytes)
        {
            return; // sınırların üstü önbelleklenmez
        }

        try
        {
            Directory.CreateDirectory(DirectoryPath);
            var path = FilePath(assetId);
            // Atomik yazım: temp + move (kısmi dosya okunmaz).
            var temp = path + ".tmp";
            File.WriteAllBytes(temp, content);
            File.Move(temp, path, overwrite: true);
            Remember(assetId, content);
        }
        catch (IOException)
        {
            // Cache yazımı başarısız olsa da servis yanıtı etkilenmez.
        }
    }

    private void Remember(Guid assetId, byte[] content)
    {
        lock (_gate)
        {
            _memory[assetId.ToString("n")] = content;
            // Basit bellek üst sınırı: 64 parça — en eski birkaç kayıt atılır.
            if (_memory.Count > 64)
            {
                foreach (var key in _memory.Keys.Take(_memory.Count - 64).ToList())
                {
                    _memory.TryRemove(key, out _);
                }
            }
        }
    }

    private string FilePath(Guid assetId) => Path.Combine(DirectoryPath, $"{assetId:n}.glb");

    private bool IsExpired(string path)
    {
        var age = DateTimeOffset.UtcNow - File.GetLastWriteTimeUtc(path);
        return age > TimeSpan.FromMinutes(options.Value.CacheTtlMinutes);
    }

    private void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // Silme yarışı — sonraki isabetsizlikte tekrar denenir.
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        lock (_gate)
        {
            _memory.Clear();
        }
    }
}
