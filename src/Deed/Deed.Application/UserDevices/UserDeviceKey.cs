using System.Security.Cryptography;
using System.Text;

namespace Deed.Application.UserDevices;

internal static class UserDeviceKey
{
    internal const int MaxDeviceIdLength = 128;

    internal static string Hash(string deviceId) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(deviceId)));

    internal static string? HashOrNull(string? deviceId) =>
        string.IsNullOrWhiteSpace(deviceId) || deviceId.Length > MaxDeviceIdLength ? null : Hash(deviceId);
}
