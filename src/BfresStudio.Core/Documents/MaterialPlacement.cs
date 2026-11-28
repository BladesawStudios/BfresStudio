namespace BfresStudio;

/// <summary>Where a material copied from the game goes in a model: on an object under a new name, or in the place of a material the model already has.</summary>
/// <remarks>
/// <see cref="Shapes"/> are the objects that end up drawn with it, and what they carry decides whether the material suits them (<see cref="Suits"/>): every one's <see cref="SkinCounts"/>, and the
/// <see cref="Attributes"/> they all have. Asking for a name the model already uses is asking to replace that material, the same as <see cref="InPlaceOf"/>: the object then plays no part.
/// </remarks>
public sealed class MaterialPlacement
{
    private readonly ModelData _model;
    private readonly int _index, _object;
    private readonly string _name;

    private MaterialPlacement(ModelData model, int index, int replaced, int shape, string name)
    {
        (_model, _index, Replaced, _object, _name) = (model, index, replaced, (uint)shape < (uint)model.Shapes.Count ? shape : -1, name);
        Shapes = [.. model.Shapes.Where((s, i) => Replaces ? s.MaterialIndex == replaced : i == _object)];
    }

    /// <summary>The position of the material that is replaced, or -1 when one is added.</summary>
    public int Replaced { get; }

    public bool Replaces => Replaced >= 0;

    public IReadOnlyList<ShapeData> Shapes { get; }

    /// <summary>The bones per vertex found among the objects, or null when there is no object.</summary>
    public IReadOnlyList<int>? SkinCounts => Shapes.Count == 0 ? null : [.. Shapes.Select(s => s.SkinCount).Distinct().Order()];

    /// <summary>The vertex attributes every one of the objects has, or null when there is no object or one lists none.</summary>
    public IReadOnlyList<string>? Attributes =>
        Shapes.Count == 0 || Shapes.Any(s => s.Attributes.Count == 0) ? null : [.. Shapes.Skip(1).Aggregate((IEnumerable<string>)Shapes[0].Attributes, (all, s) => all.Intersect(s.Attributes))];

    /// <summary>The model's material of this name, or -1.</summary>
    public static int IndexOf(ModelData model, string name)
    {
        for (int i = 0; i < model.Materials.Count; i++)
            if (model.Materials[i].Name == name) return i;
        return -1;
    }

    /// <summary>The material for an object, under a name: added when the name is free, and otherwise in the place of the material that has it.</summary>
    public static MaterialPlacement OnObject(ModelData model, int index, int shape, string name)
    {
        int taken = IndexOf(model, name.Trim());
        return taken >= 0 ? InPlaceOf(model, index, taken) : new(model, index, -1, shape, name.Trim());
    }

    /// <summary>The material in the place of one of the model's, for the objects that use that one.</summary>
    public static MaterialPlacement InPlaceOf(ModelData model, int index, int material) => new(model, index, material, -1, model.Materials[material].Name);

    /// <summary>Whether every one of the objects can be drawn with a material of this kind, by the same rule the search lists materials by.</summary>
    public bool Suits(MaterialKind kind) => MaterialSearch.Compatible(kind, SkinCounts, Attributes);

    /// <summary>The edit that does it.</summary>
    public ModelEdit Edit(string file, string key, MaterialKind kind)
    {
        if (Replaces) return new ReplaceMaterialWith(_index, Replaced, file, key, kind.Attributes, [.. kind.SkinCounts.Keys.Order()]);
        AddMaterial add = new(_index, file, key, _name);
        if (_object < 0) return add;
        int skin = SkinFit.Target(kind.SkinCounts.Keys, _model.Shapes[_object].SkinCount) ?? -1;
        return new Batch(add.Label, [add, new SetShapeMaterial(_index, _object, _model.Materials.Count, skin, kind.Attributes)]);
    }
}
