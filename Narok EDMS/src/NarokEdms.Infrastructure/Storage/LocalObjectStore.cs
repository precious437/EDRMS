using System.Security.Cryptography;
using System.Text;
using NarokEdms.Application.Interfaces;

namespace NarokEdms.Infrastructure.Storage;

/// <summary>
/// External binary object store separated from transactional metadata (TOR Section 11.2),
/// with SHA-256 content integrity, executable payload blocking, and EICAR/malware quarantine (AT-09).
/// </summary>
public sealed class LocalObjectStore : IObjectStore
{
    private static readonly HashSet<string> BlockedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".dll", ".bat", ".cmd", ".ps1", ".vbs", ".js", ".msi", ".scr", ".sh", ".com", ".hta"
    };

    private static readonly string[] MalwareSignatures =
    {
        "X5O!P%@AP[4\\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*",
        "<script>alert(",
        "MZ\u0090\u0000"
    };

    private readonly string _objectsDir;
    private readonly string _quarantineDir;
    private readonly Dictionary<string, byte[]> _memoryCache = new();
    private readonly List<string> _quarantined = new();
    private readonly object _lock = new();

    public LocalObjectStore(string? objectsDir = null, string? quarantineDir = null)
    {
        _objectsDir = objectsDir ?? Path.Combine(AppContext.BaseDirectory, "data", "objects");
        _quarantineDir = quarantineDir ?? Path.Combine(AppContext.BaseDirectory, "data", "quarantine");
        Directory.CreateDirectory(_objectsDir);
        Directory.CreateDirectory(_quarantineDir);
    }

    public StoredObjectResult StoreWithMalwareCheck(string fileName, string mimeType, byte[] content)
    {
        var hash = ComputeSha256(content);
        var ext = Path.GetExtension(fileName);

        // 1. Block executable extensions or PE binary header ("MZ")
        var hasMzHeader = content.Length >= 2 && content[0] == 0x4D && content[1] == 0x5A;
        if (BlockedExtensions.Contains(ext) ||
            mimeType.Contains("x-msdownload", StringComparison.OrdinalIgnoreCase) ||
            mimeType.Contains("x-executable", StringComparison.OrdinalIgnoreCase) ||
            hasMzHeader)
        {
            QuarantinePayload(fileName, hash, content);
            return new StoredObjectResult(false, string.Empty, hash, content.Length, "QUARANTINED",
                $"Executable payload '{fileName}' blocked and quarantined (Section 10 / AT-09).");
        }

        // 2. Scan for malware / EICAR test signatures
        var ascii = Encoding.ASCII.GetString(content);
        foreach (var sig in MalwareSignatures)
        {
            if (ascii.Contains(sig, StringComparison.OrdinalIgnoreCase))
            {
                QuarantinePayload(fileName, hash, content);
                return new StoredObjectResult(false, string.Empty, hash, content.Length, "QUARANTINED",
                    $"Antimalware signature detected in '{fileName}'; isolated in quarantine without preview exposure (AT-09).");
            }
        }

        // 3. Persist clean object addressed by SHA-256 + unique suffix
        var safeKey = $"{DateTimeOffset.UtcNow:yyyyMMdd}/{hash[..16]}-{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(_objectsDir, safeKey.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllBytes(fullPath, content);

        lock (_lock)
        {
            _memoryCache[safeKey] = content.ToArray();
        }

        return new StoredObjectResult(true, safeKey, hash, content.Length, "CLEAN");
    }

    public byte[]? Retrieve(string objectKey)
    {
        lock (_lock)
        {
            if (_memoryCache.TryGetValue(objectKey, out var cached))
            {
                return cached.ToArray();
            }
        }

        var fullPath = Path.Combine(_objectsDir, objectKey.Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(fullPath) ? File.ReadAllBytes(fullPath) : null;
    }

    public string ComputeSha256(byte[] content)
    {
        var digest = SHA256.HashData(content);
        return Convert.ToHexString(digest).ToLowerInvariant();
    }

    public IReadOnlyCollection<string> ListQuarantinedFiles()
    {
        lock (_lock)
        {
            return _quarantined.ToList();
        }
    }

    private void QuarantinePayload(string fileName, string hash, byte[] content)
    {
        var qName = $"{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{hash[..12]}-{Path.GetFileName(fileName)}.quarantine";
        var qPath = Path.Combine(_quarantineDir, qName);
        File.WriteAllBytes(qPath, content);
        lock (_lock)
        {
            _quarantined.Add(qName);
        }
    }
}

