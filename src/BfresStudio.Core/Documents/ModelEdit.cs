using System.Numerics;

namespace BfresStudio;

/// <summary>One change to the opened file, as data: what the editor applies, undoes and redoes.</summary>
/// <remarks>The label is what the Edit menu shows after Undo and Redo. Indices count in the order the panels list things, which is the file's own order.</remarks>
public abstract record ModelEdit(string Label);

/// <summary>Sets the visible bit of a material, which hides every shape drawn with it.</summary>
public sealed record SetMaterialVisible(int Model, int Material, bool Visible) : ModelEdit(Visible ? "Show Material" : "Hide Material");

/// <summary>Sets the visible bit of a bone.</summary>
public sealed record SetBoneVisible(int Model, int Bone, bool Visible) : ModelEdit(Visible ? "Show Bone" : "Hide Bone");

public sealed record RenameShape(int Model, int Shape, string Name) : ModelEdit("Rename Object");

public sealed record RenameMaterial(int Model, int Material, string Name) : ModelEdit("Rename Material");

/// <summary>Gives a shader parameter, or a render info, of a material new values.</summary>
/// <remarks><see cref="Setting"/> has the name, kind and number of values of the one it replaces.</remarks>
public sealed record SetMaterialSetting(int Model, int Material, bool RenderInfo, MaterialSetting Setting) : ModelEdit(RenderInfo ? "Change Render Info" : "Change Parameter");

/// <summary>Changes what chooses a material's shader: shader options, and the render infos that stand for options, together.</summary>
/// <remarks>The changes are made as one, since the game may have a program only for all of them at once.</remarks>
public sealed record SetShaderSettings(int Model, int Material, IReadOnlyList<SettingChange> Changes) : ModelEdit("Change Shader");

public sealed record RenameBone(int Model, int Bone, string Name) : ModelEdit("Rename Bone");

/// <summary>Several edits that undo and redo as one, applied in order.</summary>
public sealed record Batch(string Name, IReadOnlyList<ModelEdit> Edits) : ModelEdit(Name);

/// <summary>Removes a shape from its model, and its vertex buffer too when no other shape draws from it. The material stays.</summary>
public sealed record DeleteShape(int Model, int Shape) : ModelEdit("Delete Object");

/// <summary>Removes a material that no shape uses; the shapes after it keep pointing at the materials they had.</summary>
public sealed record DeleteMaterial(int Model, int Material) : ModelEdit("Delete Material");

/// <summary>Adds a texture made from a picture as <paramref name="Plan"/> says (format, selectors, size, mips) to the BNTX the file carries. With <paramref name="WriteGameFile"/> it is also written as a game texture file when the model is saved.
/// With <paramref name="InTextureFile"/> a file that carries no textures is left so, and the texture is only written as a game texture file, as Breath of the Wild's are.</summary>
public sealed record AddTexture(string Name, int Width, int Height, byte[] Rgba, TexturePlan Plan, bool WriteGameFile = true, bool InTextureFile = false) : ModelEdit("Add Texture");

/// <summary>Puts a picture, stored as <paramref name="Plan"/> says, in the place of a texture: its name and the slots that use it stay. A texture the file does not carry is only written as a game texture file when the model is saved.</summary>
public sealed record ReplaceTexture(string Name, int Width, int Height, byte[] Rgba, TexturePlan Plan) : ModelEdit("Replace Texture");

/// <summary>Stores a texture the file carries in the format picked for it, or in the rules' own choice when <paramref name="Format"/> is null. It is encoded again from the picture it was added from where there is one, else from what it holds.</summary>
public sealed record SetTextureFormat(string Name, StoredFormat? Format) : ModelEdit("Change Texture Format");

/// <summary>Adds a texture that already exists as a BNTX (a game's Tex file, or another model's): <paramref name="Bntx"/> is the whole BNTX and <paramref name="Name"/> picks the texture in it. It is copied as it is, not re-encoded. <paramref name="InTextureFile"/> is as for <see cref="AddTexture"/>.</summary>
public sealed record AddGameTexture(string Name, byte[] Bntx, bool InTextureFile = false) : ModelEdit("Add Texture");

/// <summary>Removes a texture from the list: every material slot that names it is cleared, and a texture the file carries also leaves the BNTX that holds it (a BNTX left with no texture is removed from the file with it). A texture of the game's Tex folder only loses its references; the game's files are never touched.</summary>
public sealed record DeleteTexture(string Name) : ModelEdit("Delete Texture");

/// <summary>An object to put into a model: triangles in the model's space with their normals and texture coordinates, the material it uses (an index into the model's materials), and the skin weights when it is bound to bones.</summary>
/// <remarks>Normals and Uvs may be empty (then zeros are written). Positions are as the object stands in the bind pose; for an object that is not skinned they are turned into its bone's space when it is added. Each of <paramref name="Levels"/> is a further level of detail made for it, as the share of its triangles the level keeps. <paramref name="Channels"/> are its colour sets and further texture coordinates (null for white colours), and <paramref name="Frames"/> names the tangent space attributes beyond <c>_t0</c> to make for it.</remarks>
public sealed record NewShape(string Name, int MaterialIndex, float[] Positions, float[] Normals, float[] Uvs, uint[] Indices, NewSkin? Skin = null, string? RigidBoneName = null, IReadOnlyList<float>? Levels = null,
    IReadOnlyList<VertexChannel>? Channels = null, IReadOnlyList<string>? Frames = null);

/// <summary>Skin weights by bone name: <see cref="Influences"/> slots a vertex, each an index into <see cref="BoneNames"/> and a weight. A name the model's skeleton lacks is dropped, and a vertex left with no weight is bound to the object's rigid bone.</summary>
public sealed record NewSkin(IReadOnlyList<string> BoneNames, int Influences, int[] Bones, float[] Weights);

/// <summary>Adds objects (for instance those of an imported model file) to a model. Objects without skin ride <paramref name="RigidBone"/>; skinned ones are bound to the model's own skeleton by bone name.</summary>
public sealed record AddShapes(int Model, IReadOnlyList<NewShape> Shapes, int RigidBone) : ModelEdit("Import Objects");

/// <summary>A bone to build a skeleton from: its pose under its parent (the index of its parent, or -1 for a root, which always comes before its children) and where it stands in the model at rest.</summary>
public sealed record NewBone(string Name, int Parent, Vector3 Scale, Quaternion Rotation, Vector3 Position, Matrix4x4 BindWorld);

/// <summary>Replaces a model's skeleton with new bones, all of them skinnable. The model must have no objects (they point at the old bones): delete them first, in the same <see cref="Batch"/>.</summary>
public sealed record ReplaceSkeleton(int Model, IReadOnlyList<NewBone> Bones) : ModelEdit("Replace Skeleton");

/// <summary>Removes a bone that has no child bones, is not skinned to and carries no shape.</summary>
public sealed record DeleteBone(int Model, int Bone) : ModelEdit("Delete Bone");

/// <summary>Puts clips into the file as its animations: each takes the place of the one of its name and family, or joins the others. They were made for the model given.</summary>
public sealed record ImportAnimations(int Model, IReadOnlyList<AnimationClip> Clips) : ModelEdit(Clips.Count == 1 ? "Import Animation" : "Import Animations");

/// <summary>Applies <see cref="ModelEdit"/>s to the file behind a <see cref="ModelDocument"/> and writes it back.</summary>
/// <remarks>
/// A document is immutable, so each edit returns the document that shows it, and undo and redo return the ones before and after. An edit that cannot be made (an empty or taken name, an index that is not
/// there) throws <see cref="InvalidOperationException"/> with a message the UI shows, and changes nothing.
/// </remarks>
public interface IModelEditor
{
    ModelDocument Apply(ModelDocument current, ModelEdit edit);

    /// <summary>The label of the edit Undo would take back, or null when there is none.</summary>
    string? UndoLabel { get; }

    string? RedoLabel { get; }

    ModelDocument Undo();

    ModelDocument Redo();

    /// <summary>True when the file differs from what was last written or opened.</summary>
    bool Dirty { get; }

    /// <summary>The positions, in the file as it was opened, of the shapes of a model that have been deleted, so a picture made from the opened file can leave them out.</summary>
    IReadOnlySet<int> RemovedShapes(int model);

    /// <summary>The position in the file as it was opened of the material now at <paramref name="index"/>, so a picture made from the opened file can find it after materials were deleted.</summary>
    int OriginalMaterial(int model, int index);

    /// <summary>The file as it would be written now, not compressed.</summary>
    byte[] Write();

    /// <summary>The file as <see cref="Write"/> gives it, with the textures the document holds for other files put in, for a renderer to draw them from.</summary>
    byte[] WritePreview(ModelDocument document) => Write();

    /// <summary>Says the current state is the one on disk.</summary>
    void MarkSaved();
}
