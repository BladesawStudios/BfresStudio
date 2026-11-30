using BfShaderSharp.Lookup;
using BfShaderSharp.Materials;

namespace BfresStudio.Import;

/// <summary>Works out, from the programs a shading model has, what each shader setting of a material can be changed to.</summary>
/// <remarks>
/// The choices a material makes are read as the renderer reads them: its options, then the options its render infos stand for. A value is offered only where a program has it, changing at most two
/// other settings with it, and only where the material states each of those: an option is never added to a material.
/// </remarks>
internal sealed class ShaderChoiceFinder
{
    private const string Default = ShaderSetting.LeftAtDefault;
    private const int Alongside = 2;

    private readonly ProgramVariants _variants;
    private readonly bool _writesDefault;
    private readonly Dictionary<string, string> _held, _choices = [], _words;
    private readonly Dictionary<string, RenderInfoOptions.Rule> _driven;
    private IReadOnlyList<OptionVariant> _found = [];

    private ShaderChoiceFinder(ProgramVariants variants, MaterialData material, bool writesDefault)
    {
        (_variants, _writesDefault) = (variants, writesDefault);
        _held = material.Options.GroupBy(o => o.Key).ToDictionary(g => g.Key, g => g.First().Value);
        _words = (material.RenderInfos ?? []).Where(i => i.Kind == MaterialSettingKind.Text && i.Count == 1).GroupBy(i => i.Name).ToDictionary(g => g.Key, g => g.First().Words[0]);
        _driven = RenderInfoOptions.Rules.Where(r => _words.ContainsKey(r.RenderInfo) && variants.DefaultOf(r.Option) is not null).ToDictionary(r => r.Option);
        foreach (var (name, value) in _held)
            if (value != Default && variants.DefaultOf(name) is not null) _choices[name] = MaterialShaderSelector.ChoiceOf(value);
        foreach (RenderInfoOptions.Rule rule in _driven.Values)
            if (IndexOf(rule, _words[rule.RenderInfo]) is { } choice) _choices[rule.Option] = choice;
    }

    // A game that writes options left at the default as such (every one but Breath of the Wild) can be given the default back.
    public static MaterialShaders Of(ProgramVariants variants, MaterialData material, bool writesDefault)
    {
        ShaderChoiceFinder finder = new(variants, material, writesDefault);
        if (!variants.IsCompiled(finder._choices)) return MaterialShaders.Locked("The game has no program with exactly this material's choices, so they are left as they are.");
        finder._found = variants.Variants(finder._choices, Alongside);
        return new MaterialShaders(null, [.. finder.Options(), .. finder._driven.Values.Select(finder.RenderInfo)]);
    }

    private IEnumerable<ShaderSetting> Options()
    {
        foreach (var (name, value) in _held)
        {
            if (_variants.DefaultOf(name) is not { } usual) continue;
            if (_driven.TryGetValue(name, out RenderInfoOptions.Rule? rule)) yield return new ShaderSetting(name, false, [], SetBy: rule.RenderInfo);
            else yield return new ShaderSetting(name, false, [.. Alternatives(name, value)], Written(name, Default, usual));
        }
    }

    private IEnumerable<ShaderAlternative> Alternatives(string name, string held)
    {
        string current = Current(name), usual = _variants.DefaultOf(name)!;
        if (_writesDefault && held != Default && Linked(name, usual, current) is { } back)
            yield return new ShaderAlternative(Default, [new SettingChange(name, false, Default), .. back]);
        foreach (string choice in _variants.ChoicesOf(name))
        {
            if (choice == current || Linked(name, choice, current) is not { } also) continue;
            string value = Written(name, held, choice);
            yield return new ShaderAlternative(value, [new SettingChange(name, false, value), .. also]);
        }
    }

    private ShaderSetting RenderInfo(RenderInfoOptions.Rule rule)
    {
        string now = _words[rule.RenderInfo], current = Current(rule.Option);
        List<ShaderAlternative> alternatives = [];
        foreach (string word in rule.Words.Union(RenderInfoWords.Of(rule.RenderInfo)))
        {
            // A word the engine's list lacks leaves the option to the material's own choice, or the default.
            string choice = IndexOf(rule, word) ?? (_held.GetValueOrDefault(rule.Option) is { } own and not Default ? MaterialShaderSelector.ChoiceOf(own) : _variants.DefaultOf(rule.Option)!);
            if (word != now && Linked(rule.Option, choice, current) is { } also) alternatives.Add(new ShaderAlternative(word, [new SettingChange(rule.RenderInfo, true, word), .. also]));
        }

        return new ShaderSetting(rule.RenderInfo, true, alternatives);
    }

    // The other changes that giving an option a choice needs: none for the choice it has, null where no program has it or a change cannot be made.
    private List<SettingChange>? Linked(string option, string choice, string current)
    {
        if (choice == current) return [];
        if (_found.FirstOrDefault(v => v.Option == option && v.Choice == choice) is not { } variant) return null;
        List<SettingChange> changes = [];
        foreach (var (name, other) in variant.Also)
        {
            if (_driven.TryGetValue(name, out RenderInfoOptions.Rule? rule))
            {
                if (!int.TryParse(other, out int at) || (uint)at >= (uint)rule.Words.Count) return null;
                changes.Add(new SettingChange(rule.RenderInfo, true, rule.Words[at]));
            }
            else if (_held.TryGetValue(name, out string? held)) changes.Add(new SettingChange(name, false, Written(name, held, other)));
            else return null;
        }

        return changes;
    }

    private string Current(string option) => _choices.GetValueOrDefault(option) ?? _variants.DefaultOf(option)!;

    // A choice as a material holds it: True and False where it already does, or where it left an on-off option at the default in a game that writes them so.
    private string Written(string option, string held, string choice)
    {
        bool words = held is "True" or "False" || held == Default && _writesDefault && _variants.ChoicesOf(option) is ["0", "1"] or ["1", "0"];
        return words && choice is "0" or "1" ? choice == "1" ? "True" : "False" : choice;
    }

    private static string? IndexOf(RenderInfoOptions.Rule rule, string word) => rule.Words.ToList().IndexOf(word) is var at and >= 0 ? at.ToString() : null;
}
