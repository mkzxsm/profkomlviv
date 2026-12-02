using Org.BouncyCastle.Crypto.Digests;

namespace ProfkomBackend.Services.Signature
{
    /// <summary>Гешування документів для контролю цілісності підписаних заяв (NFR-SEC-3).</summary>
    public static class DocumentHashing
    {
        /// <summary>ДСТУ 7564:2014 «Купина», 256 біт (32 байти; base64 — 44 символи).</summary>
        public static byte[] Kupyna256(ReadOnlySpan<byte> data)
        {
            var digest = new Dstu7564Digest(256);
            digest.BlockUpdate(data);
            var output = new byte[digest.GetDigestSize()];
            digest.DoFinal(output, 0);
            return output;
        }
    }
}
