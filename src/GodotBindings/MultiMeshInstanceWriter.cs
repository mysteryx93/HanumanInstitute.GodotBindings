namespace HanumanInstitute.GodotBindings;

/// <summary>
/// Writes one instance in the buffer of a MultiMesh, in the layout its format declares:
/// the transform, then the color when the MultiMesh uses colors, then the custom data when it uses custom data.
/// </summary>
public readonly ref struct MultiMeshInstanceWriter
{
    private readonly Span<float> _values;
    private readonly int _transformSize;
    private readonly int _color;
    private readonly int _customData;

    /// <summary>
    /// Initializes a writer over the values of one instance.
    /// </summary>
    /// <param name="values">The values of the instance, as long as the stride of the format.</param>
    /// <param name="transformFormat">The transform format of the MultiMesh.</param>
    /// <param name="useColors">Whether the MultiMesh stores a color per instance.</param>
    /// <param name="useCustomData">Whether the MultiMesh stores custom data per instance.</param>
    /// <exception cref="ArgumentException">The values are not as long as the stride of the format.</exception>
    public MultiMeshInstanceWriter(Span<float> values, MultiMesh.TransformFormatEnum transformFormat, bool useColors, bool useCustomData)
    {
        _transformSize = transformFormat == MultiMesh.TransformFormatEnum.Transform2D ? 8 : 12;
        _color = useColors ? _transformSize : -1;
        _customData = useCustomData ? _transformSize + (useColors ? 4 : 0) : -1;
        if (values.Length != GetStride(transformFormat, useColors, useCustomData))
        {
            throw new ArgumentException("The values must be as long as the stride of the format.", nameof(values));
        }
        _values = values;
    }

    /// <summary>
    /// Gets the number of values that one instance takes in a MultiMesh buffer.
    /// </summary>
    /// <param name="transformFormat">The transform format of the MultiMesh.</param>
    /// <param name="useColors">Whether the MultiMesh stores a color per instance.</param>
    /// <param name="useCustomData">Whether the MultiMesh stores custom data per instance.</param>
    /// <returns>The number of float values per instance.</returns>
    public static int GetStride(MultiMesh.TransformFormatEnum transformFormat, bool useColors, bool useCustomData) =>
        (transformFormat == MultiMesh.TransformFormatEnum.Transform2D ? 8 : 12) + (useColors ? 4 : 0) + (useCustomData ? 4 : 0);

    /// <summary>
    /// Sets the transform of a 3D instance.
    /// </summary>
    /// <param name="transform">The transform.</param>
    /// <exception cref="InvalidOperationException">The MultiMesh uses 2D transforms.</exception>
    public void SetTransform(in Transform3D transform)
    {
        if (_transformSize != 12)
        {
            throw new InvalidOperationException("The MultiMesh uses 2D transforms.");
        }
        // Godot stores the 3 × 4 matrix by rows: the basis row, then the origin component.
        var values = _values;
        values[0] = transform.Basis.X.X;
        values[1] = transform.Basis.Y.X;
        values[2] = transform.Basis.Z.X;
        values[3] = transform.Origin.X;
        values[4] = transform.Basis.X.Y;
        values[5] = transform.Basis.Y.Y;
        values[6] = transform.Basis.Z.Y;
        values[7] = transform.Origin.Y;
        values[8] = transform.Basis.X.Z;
        values[9] = transform.Basis.Y.Z;
        values[10] = transform.Basis.Z.Z;
        values[11] = transform.Origin.Z;
    }

    /// <summary>
    /// Sets the transform of a 2D instance.
    /// </summary>
    /// <param name="transform">The transform.</param>
    /// <exception cref="InvalidOperationException">The MultiMesh uses 3D transforms.</exception>
    public void SetTransform(in Transform2D transform)
    {
        if (_transformSize != 8)
        {
            throw new InvalidOperationException("The MultiMesh uses 3D transforms.");
        }
        // Godot stores the 2 × 3 matrix by rows, with an unused value before each origin component.
        var values = _values;
        values[0] = transform.X.X;
        values[1] = transform.Y.X;
        values[2] = 0;
        values[3] = transform.Origin.X;
        values[4] = transform.X.Y;
        values[5] = transform.Y.Y;
        values[6] = 0;
        values[7] = transform.Origin.Y;
    }

    /// <summary>
    /// Sets the color of the instance, which a shader reads as COLOR.
    /// </summary>
    /// <param name="color">The color.</param>
    /// <exception cref="InvalidOperationException">The MultiMesh does not use colors.</exception>
    public void SetColor(Color color) =>
        Set(_color >= 0 ? _color : throw new InvalidOperationException("The MultiMesh does not use colors."), color);

    /// <summary>
    /// Sets the custom data of the instance, which a shader reads as INSTANCE_CUSTOM.
    /// </summary>
    /// <param name="data">Four values to pass to the shader.</param>
    /// <exception cref="InvalidOperationException">The MultiMesh does not use custom data.</exception>
    public void SetCustomData(Color data) =>
        Set(_customData >= 0 ? _customData : throw new InvalidOperationException("The MultiMesh does not use custom data."), data);

    // Writes four values at an offset of the instance.
    private void Set(int offset, Color value)
    {
        var values = _values;
        values[offset] = value.R;
        values[offset + 1] = value.G;
        values[offset + 2] = value.B;
        values[offset + 3] = value.A;
    }

    // Writes the identity transform, a white color and zero custom data, as a new instance starts.
    internal void Reset()
    {
        _values.Clear();
        // The diagonal of the matrix: the first two rows start at 0 and 4 in both layouts.
        _values[0] = 1;
        _values[5] = 1;
        if (_transformSize == 12)
        {
            _values[10] = 1;
        }
        if (_color >= 0)
        {
            _values.Slice(_color, 4).Fill(1);
        }
    }
}
