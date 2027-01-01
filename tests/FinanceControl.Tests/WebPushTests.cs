using System.Security.Cryptography;
using System.Text;
using FinanceControl.Domain.Push;

namespace FinanceControl.Tests;

public class WebPushTests
{
    [Fact]
    public void Encrypt_matches_rfc8291_appendix_a_example()
    {
        var asPublic = Base64Url.Decode("BP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A8");
        using var serverKey = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            D = Base64Url.Decode("yfWPiYE-n46HLnH0KqZOF1fJJU3MYrct3AELtAQ-oRw"),
            Q = new ECPoint { X = asPublic[1..33], Y = asPublic[33..65] },
        });

        var body = WebPushCrypto.Encrypt(
            Encoding.UTF8.GetBytes("When I grow up, I want to be a watermelon"),
            Base64Url.Decode("BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4"),
            Base64Url.Decode("BTBZMqHH6r4Tts7J_aSIgg"),
            Base64Url.Decode("DGv6ra1nlYgDCS1FRnbzlw"),
            serverKey);

        Assert.Equal(
            "DGv6ra1nlYgDCS1FRnbzlwAAEABBBP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A_yl95bQpu6cVPTpK4Mqgkf1CXztLVBSt2Ks3oZwbuwXPXLWyouBWLVWGNWQexSgSxsj_Qulcy4a-fN",
            Base64Url.Encode(body));
    }

    [Fact]
    public void Vapid_header_has_valid_es256_signature_for_endpoint_origin()
    {
        var keys = WebPushCrypto.GenerateVapidKeys();
        var header = WebPushCrypto.VapidAuthorization("https://web.push.apple.com/QGuQyavXutnMH...", "https://exemplo.app", keys, DateTimeOffset.UnixEpoch);

        Assert.StartsWith("vapid t=", header);
        var token = header["vapid t=".Length..header.IndexOf(',')];
        var parts = token.Split('.');
        Assert.Equal(3, parts.Length);

        var claims = Encoding.UTF8.GetString(Base64Url.Decode(parts[1]));
        Assert.Contains("\"aud\":\"https://web.push.apple.com\"", claims);
        Assert.Contains("\"exp\":43200", claims);

        var pub = Base64Url.Decode(keys.PublicKey);
        using var ecdsa = ECDsa.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = pub[1..33], Y = pub[33..65] },
        });
        Assert.True(ecdsa.VerifyData(
            Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"),
            Base64Url.Decode(parts[2]),
            HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
        Assert.EndsWith($"k={keys.PublicKey}", header);
    }
}
