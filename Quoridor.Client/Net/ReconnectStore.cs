using System.Security.Cryptography;
using System.Text;

namespace Quoridor.Client.Net;

/// <summary>서버·닉네임별 복귀 자격을 사용자 개인 폴더에 보관한다.</summary>
internal static class ReconnectStore
{
    private static string PathFor(string host, int port, string name)
    {
        string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{host.ToLowerInvariant()}:{port}:{name}")));
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Quoridor", $"session_{key}.txt");
    }

    public static string? Read(string host, int port, string name)
    {
        try
        {
            string path = PathFor(host, port, name);
            return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    public static void Save(string host, int port, string name, string? token)
    {
        if (string.IsNullOrEmpty(token)) return;
        try
        {
            string path = PathFor(host, port, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, token, Encoding.UTF8);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public static void Remove(string host, int port, string name)
    {
        try { File.Delete(PathFor(host, port, name)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
