using System.Net;
using System.Net.Sockets;

namespace CSharp_Appium.Infrastructure.PreChecks;

public static class PortChecks
{
    public static int ResolvePort(int preferredPort)
    {
        if (IsPortFree(preferredPort))
            return preferredPort;

        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static bool IsPortFree(int port)
    {
        try
        {
            using var listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }
}