namespace BfresStudio;

/// <summary>Where a material picked from the game is to go: which model of the open file, and either an object there under a name or the place of one of its materials.</summary>
/// <remarks>
/// Asked to replace (<see cref="Replace"/>), it stays on a material; asked to add (<see cref="Add"/>), the name typed decides, since one the model already has asks to replace that material.
/// <see cref="Settle"/> brings the choices back inside the document, which an undo may have changed under them, and gives the <see cref="MaterialPlacement"/> they make.
/// </remarks>
public sealed class MaterialDestination
{
    public int Model { get; private set; }

    // -1 for none.
    public int Target { get; set; } = -1;

    // -1 for none.
    public int Replacing { get; private set; } = -1;

    public bool Replaces { get; private set; }

    // A field, so a text box can write to it.
    public string Name = "";

    public void Add(int model)
    {
        (Model, Target, Replacing, Name) = (model, -1, -1, "");
        Replaces = false;
    }

    public void Replace(int model, int material)
    {
        Add(model);
        Replacing = material;
        Replaces = true;
    }

    // Choices made among one model's objects and materials reset for another.
    public void Move(int model)
    {
        (Model, Target, Name) = (model, -1, "");
        if (Replacing >= 0) Replacing = 0;
    }

    public ModelData In(ModelDocument document) => document.Models[Model];

    // Defaults to the model's first selected object.
    public MaterialPlacement Settle(ModelDocument document, IReadOnlyCollection<ShapeSelection> selected)
    {
        if ((uint)Model >= (uint)document.Models.Count) Model = 0;
        ModelData chosen = In(document);
        if (Target < 0 || Target >= chosen.Shapes.Count)
            Target = selected.Count > 0 && selected.First() is { } first && first.Model == Model && first.Shape < chosen.Shapes.Count ? first.Shape : 0;
        if (Replacing >= chosen.Materials.Count) Replacing = -1;
        MaterialPlacement meant = Placement(document);
        Replaces = meant.Replaces;
        return meant;
    }

    public MaterialPlacement Placement(ModelDocument document) => Placement(document, Name);

    // Outside a replace request, the typed name follows the material picked.
    public void ChooseReplaced(ModelDocument document, int material)
    {
        if (Replacing >= 0) Replacing = material;
        else Name = In(document).Materials[material].Name;
    }

    // A name that replaces stays while browsing; a new name follows the pick.
    public void Browse(ModelDocument document)
    {
        if (MaterialPlacement.IndexOf(In(document), Name.Trim()) < 0) Name = "";
    }

    public void Suggest(ModelDocument document, string stem)
    {
        if (Replacing < 0 && Name.Length == 0) Name = FreeName(In(document), stem);
    }

    public ModelEdit Edit(ModelDocument document, MaterialCatalogue catalogue, MaterialEntry entry)
    {
        string name = Name.Trim().Length > 0 ? Name : FreeName(In(document), entry.Name);
        return Placement(document, name).Edit(catalogue.FileOf(entry), entry.Key, catalogue.Kinds[entry.Kind]);
    }

    // Previews on a copy of the model, where an added material gets an unused name.
    public CataloguePreviewRequest OnModel(ModelDocument document, MaterialCatalogue catalogue, MaterialEntry entry, string file)
    {
        MaterialPlacement placement = Placement(document);
        MaterialPlacement shown = placement.Replaces ? placement : MaterialPlacement.OnObject(In(document), Model, Target, CataloguePreviewRequest.AddedName);
        string seen = shown.Replaces ? In(document).Materials[shown.Replaced].Name : CataloguePreviewRequest.AddedName;
        string key = $"object|{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(document)}|{Model}|{Replacing}|{shown.Replaced}|{Target}|{file}|{entry.Key}";
        return new(key, file, seen, document, shown.Edit(catalogue.FileOf(entry), entry.Key, catalogue.Kinds[entry.Kind]), Model);
    }

    public static string FreeName(ModelData model, string stem)
    {
        HashSet<string> taken = [.. model.Materials.Select(m => m.Name)];
        if (!taken.Contains(stem)) return stem;
        for (int n = 1; ; n++)
        {
            string name = $"{stem}_{n}";
            if (!taken.Contains(name)) return name;
        }
    }

    private MaterialPlacement Placement(ModelDocument document, string name) =>
        Replacing >= 0 ? MaterialPlacement.InPlaceOf(In(document), Model, Replacing) : MaterialPlacement.OnObject(In(document), Model, Target, name);
}
