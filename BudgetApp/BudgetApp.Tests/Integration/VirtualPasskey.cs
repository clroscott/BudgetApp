using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BudgetApp.Tests.Integration;

// Disposable test authenticator. Tests exercise the real .NET WebAuthn verifier,
// not a mocked "successful" credential. No production signing code uses this.
internal sealed class VirtualPasskey : IDisposable
{
    private readonly ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly byte[] credentialId = RandomNumberGenerator.GetBytes(32);
    private uint count;
    public string Id => Convert.ToBase64String(credentialId);
    private static string Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    private static byte[] ClientData(string type, string challenge, string origin) => JsonSerializer.SerializeToUtf8Bytes(new { type, challenge, origin, crossOrigin = false });
    public string Attest(string optionsJson, string origin = "https://localhost", bool userVerified = true)
    {
        using var options = JsonDocument.Parse(optionsJson);
        var client = ClientData("webauthn.create", options.RootElement.GetProperty("challenge").GetString()!, origin);
        var rp = options.RootElement.GetProperty("rp").GetProperty("id").GetString()!;
        var point = key.ExportParameters(false).Q;
        var cose = Join([0xa5, 0x01, 0x02, 0x03, 0x26, 0x20, 0x01, 0x21], Bytes(point.X!), [0x22], Bytes(point.Y!));
        var length = new byte[2]; System.Buffers.Binary.BinaryPrimitives.WriteUInt16BigEndian(length, (ushort)credentialId.Length);
        var authData = Join(SHA256.HashData(Encoding.UTF8.GetBytes(rp)), [userVerified ? (byte)0x45 : (byte)0x41], new byte[4], new byte[16], length, credentialId, cose);
        var attestation = Join([0xa3], Text("fmt"), Text("none"), Text("attStmt"), [0xa0], Text("authData"), Bytes(authData));
        return JsonSerializer.Serialize(new { id = Url(credentialId), rawId = Url(credentialId), type = "public-key", authenticatorAttachment = "platform",
            response = new { clientDataJSON = Url(client), attestationObject = Url(attestation), transports = new[] { "internal" } }, clientExtensionResults = new { } });
    }
    public string Assert(string optionsJson, string origin = "https://localhost", bool userVerified = true, uint? signCount = null)
    {
        using var options = JsonDocument.Parse(optionsJson);
        var client = ClientData("webauthn.get", options.RootElement.GetProperty("challenge").GetString()!, origin);
        var rp = options.RootElement.GetProperty("rpId").GetString()!; var counter = new byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(counter, signCount ?? ++count);
        var authData = Join(SHA256.HashData(Encoding.UTF8.GetBytes(rp)), [userVerified ? (byte)5 : (byte)1], counter);
        var signature = key.SignData(Join(authData, SHA256.HashData(client)), HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        return JsonSerializer.Serialize(new { id = Url(credentialId), rawId = Url(credentialId), type = "public-key", authenticatorAttachment = "platform",
            response = new { clientDataJSON = Url(client), authenticatorData = Url(authData), signature = Url(signature), userHandle = (string?)null }, clientExtensionResults = new { } });
    }
    private static byte[] Join(params byte[][] values) => values.SelectMany(x => x).ToArray();
    private static byte[] Text(string value) => Item(0x60, Encoding.UTF8.GetBytes(value));
    private static byte[] Bytes(byte[] value) => Item(0x40, value);
    private static byte[] Item(int type, byte[] value) => value.Length < 24 ? Join([(byte)(type + value.Length)], value) :
        value.Length < 256 ? Join([(byte)(type + 24), (byte)value.Length], value) : throw new InvalidOperationException("Test CBOR fixture too large.");
    public void Dispose() => key.Dispose();
}
