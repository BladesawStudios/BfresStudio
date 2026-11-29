namespace BfresStudio;

/// <summary>Which tab of the inspector is showing.</summary>
public enum InspectorTab
{
    General,
    Materials,
    Textures,
    Animations,
}

/// <summary>What is selected in the outliner: a shape (and with it that shape's material) of one model, or nothing.</summary>
public readonly record struct ShapeSelection(int Model, int Shape);

/// <summary>What the user chose when asked about unsaved changes.</summary>
public enum UnsavedAnswer
{
    Save,
    Discard,
    Cancel,
}

/// <summary>A bone of one model's skeleton, picked in the outliner or the viewport.</summary>
public readonly record struct BoneSelection(int Model, int Bone);

/// <summary>A material of one model, picked in the materials tab or through the shape that uses it.</summary>
public readonly record struct MaterialSelection(int Model, int Material);
