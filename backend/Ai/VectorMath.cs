namespace ExpenseTracker.Api.Ai;

/// <summary>Vector helpers for semantic search over stored embeddings.</summary>
public static class VectorMath
{
    /// <summary>Scales a vector to unit length, so cosine similarity becomes a plain dot product.</summary>
    public static float[] Normalize(float[] v)
    {
        double sum = 0;
        foreach (var x in v) sum += x * x;
        if (sum == 0) return v;
        var len = (float)Math.Sqrt(sum);
        return v.Select(x => x / len).ToArray();
    }

    /// <summary>Cosine similarity of two unit-length vectors.</summary>
    public static float Cosine(float[] a, float[] b)
    {
        if (a.Length != b.Length) return 0; // e.g. vectors from a different embedding model
        float dot = 0;
        for (int i = 0; i < a.Length; i++) dot += a[i] * b[i];
        return dot;
    }

    /// <summary>Embeddings are stored in SQLite as little-endian float32 bytes.</summary>
    public static byte[] ToBytes(float[] v)
    {
        var bytes = new byte[v.Length * sizeof(float)];
        Buffer.BlockCopy(v, 0, bytes, 0, bytes.Length);
        return bytes;
    }

    public static float[] FromBytes(byte[] bytes)
    {
        var v = new float[bytes.Length / sizeof(float)];
        Buffer.BlockCopy(bytes, 0, v, 0, bytes.Length);
        return v;
    }
}
