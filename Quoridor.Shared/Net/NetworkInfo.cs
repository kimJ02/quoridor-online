using System.Net;
using System.Net.Sockets;

namespace Quoridor.Net;

public static class NetworkInfo
{
    /// <summary>이 PC 의 IPv4 주소들 (다른 PC 가 접속할 때 입력하는 주소). 127.0.0.1 은 제외.</summary>
    public static List<string> LocalIPv4Addresses()
    {
        try
        {
            return Dns.GetHostAddresses(Dns.GetHostName())
                .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))
                .Select(a => a.ToString())
                .ToList();
        }
        catch (SocketException)
        {
            return new List<string>();
        }
    }
}
