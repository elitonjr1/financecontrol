using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace FinanceControl.Domain.Push;

/// <summary>
/// Web Push sem pacote externo: criptografia do conteúdo (RFC 8291, aes128gcm)
/// e assinatura VAPID (RFC 8292, ES256). Funciona com o serviço de push da Apple
/// (iPhone com o app na tela inicial, iOS 16.4+), do Chrome e do Firefox.
/// </summary>
public static class WebPushCrypto
{
    private const int RecordSize = 4096;
    private const int TagLength = 16;

    public sealed record VapidKeys(string PublicKey, string PrivateKey);

    /// <summary>Gera um par de chaves VAPID (P-256) em base64url, para colocar na configuração.</summary>
    public static VapidKeys GenerateVapidKeys()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var p = ecdsa.ExportParameters(true);
        return new VapidKeys(Base64Url.Encode(UncompressedPoint(p.Q)), Base64Url.Encode(p.D!));
    }

    /// <summary>
    /// Criptografa a mensagem para uma assinatura do navegador.
    /// </summary>
    /// <param name="userAgentPublicKey">Chave p256dh da assinatura (65 bytes, ponto não comprimido).</param>
    /// <param name="authSecret">Segredo auth da assinatura (16 bytes).</param>
    public static byte[] Encrypt(byte[] plaintext, byte[] userAgentPublicKey, byte[] authSecret, byte[]? salt = null, ECDiffieHellman? serverKey = null)
    {
        if (userAgentPublicKey.Length != 65 || userAgentPublicKey[0] != 0x04)
            throw new ArgumentException("p256dh inválida.", nameof(userAgentPublicKey));
        if (plaintext.Length > RecordSize - TagLength - 1 - 86)
            throw new ArgumentException("Mensagem grande demais para um push.", nameof(plaintext));

        salt ??= RandomNumberGenerator.GetBytes(16);
        using var ownedKey = serverKey is null ? ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256) : null;
        var asKey = serverKey ?? ownedKey!;
        var asPublic = UncompressedPoint(asKey.ExportParameters(false).Q);

        using var uaKey = ImportPublicKey(userAgentPublicKey);
        var ecdhSecret = asKey.DeriveRawSecretAgreement(uaKey.PublicKey);

        // IKM = HKDF(auth_secret, ecdh_secret, "WebPush: info" || 0x00 || ua_public || as_public, 32)
        var keyInfo = Concat(Encoding.ASCII.GetBytes("WebPush: info\0"), userAgentPublicKey, asPublic);
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, ecdhSecret, 32, authSecret, keyInfo);

        var prk = HKDF.Extract(HashAlgorithmName.SHA256, ikm, salt);
        var cek = HKDF.Expand(HashAlgorithmName.SHA256, prk, 16, Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm\0"));
        var nonce = HKDF.Expand(HashAlgorithmName.SHA256, prk, 12, Encoding.ASCII.GetBytes("Content-Encoding: nonce\0"));

        // Um único registro: conteúdo + delimitador 0x02 (último registro), sem preenchimento extra.
        var padded = new byte[plaintext.Length + 1];
        plaintext.CopyTo(padded, 0);
        padded[^1] = 0x02;

        var cipher = new byte[padded.Length];
        var tag = new byte[TagLength];
        using (var aes = new AesGcm(cek, TagLength))
            aes.Encrypt(nonce, padded, cipher, tag);

        // Cabeçalho: salt(16) || rs(4, big-endian) || idlen(1) || keyid(as_public)
        var header = new byte[16 + 4 + 1 + asPublic.Length];
        salt.CopyTo(header, 0);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(16), RecordSize);
        header[20] = (byte)asPublic.Length;
        asPublic.CopyTo(header, 21);

        return Concat(header, cipher, tag);
    }

    /// <summary>Monta o cabeçalho Authorization: vapid t=JWT, k=chave pública.</summary>
    public static string VapidAuthorization(string endpoint, string subject, VapidKeys keys, DateTimeOffset now)
    {
        var uri = new Uri(endpoint);
        var audience = $"{uri.Scheme}://{uri.Authority}";

        var header = Base64Url.Encode(Encoding.UTF8.GetBytes("{\"typ\":\"JWT\",\"alg\":\"ES256\"}"));
        var exp = now.AddHours(12).ToUnixTimeSeconds();
        var claims = Base64Url.Encode(Encoding.UTF8.GetBytes(
            $"{{\"aud\":\"{audience}\",\"exp\":{exp},\"sub\":\"{subject.Replace("\"", "")}\"}}"));

        var publicKey = Base64Url.Decode(keys.PublicKey);
        using var ecdsa = ECDsa.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            D = Base64Url.Decode(keys.PrivateKey),
            Q = new ECPoint { X = publicKey[1..33], Y = publicKey[33..65] },
        });

        var signingInput = Encoding.ASCII.GetBytes($"{header}.{claims}");
        var signature = ecdsa.SignData(signingInput, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);

        return $"vapid t={header}.{claims}.{Base64Url.Encode(signature)}, k={keys.PublicKey}";
    }

    internal static ECDiffieHellman ImportPublicKey(byte[] uncompressed) =>
        ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = uncompressed[1..33], Y = uncompressed[33..65] },
        });

    internal static byte[] UncompressedPoint(ECPoint q) => Concat([0x04], q.X!, q.Y!);

    private static byte[] Concat(params byte[][] parts)
    {
        var result = new byte[parts.Sum(p => p.Length)];
        var offset = 0;
        foreach (var p in parts)
        {
            p.CopyTo(result, offset);
            offset += p.Length;
        }
        return result;
    }
}

public static class Base64Url
{
    public static string Encode(byte[] data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static byte[] Decode(string text)
    {
        var s = text.Trim().Replace('-', '+').Replace('_', '/');
        s = s.PadRight(s.Length + (4 - s.Length % 4) % 4, '=');
        return Convert.FromBase64String(s);
    }
}
