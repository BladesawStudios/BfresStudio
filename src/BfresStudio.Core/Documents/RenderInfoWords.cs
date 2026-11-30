namespace BfresStudio;

/// <summary>The words the three games' materials give their render infos, for an editor to offer.</summary>
/// <remarks>
/// Gathered from every material of Tears of the Kingdom, Breath of the Wild and the Switch 2 Ocarina of Time, so every word listed is one a game uses. A render info that is not listed holds
/// whatever is typed.
/// </remarks>
public static class RenderInfoWords
{
    private static readonly string[] Switches = ["false", "true"], Digits = ["0", "1"], Factors = ["zero", "one", "src_alpha", "one_minus_src_alpha", "one_minus_src_color"];

    private static readonly Dictionary<string, string[]> Known = new()
    {
        ["gsys_alpha_test_enable"] = Switches,
        ["gsys_alpha_test_func"] = ["never", "less", "equal", "lequal", "greater", "notequal", "gequal", "always"],
        ["gsys_color_blend_alpha_dst_func"] = Factors,
        ["gsys_color_blend_alpha_op"] = ["add"],
        ["gsys_color_blend_alpha_src_func"] = Factors,
        ["gsys_color_blend_rgb_dst_func"] = Factors,
        ["gsys_color_blend_rgb_op"] = ["add", "max"],
        ["gsys_color_blend_rgb_src_func"] = Factors,
        ["gsys_depth_test_enable"] = Switches,
        ["gsys_depth_test_func"] = ["always", "equal", "greater", "lequal", "less"],
        ["gsys_depth_test_write"] = Switches,
        ["gsys_meshlet_override"] = ["auto", "none", "taskmesh"],
        ["gsys_pass"] = ["no_setting", "reduced_buffer", "seal", "xlu_water"],
        ["gsys_priority_hint"] = ["effect", "field_ground", "field_wall", "none", "npc", "object", "player", "vr"],
        ["gsys_render_state_blend_mode"] = ["color", "none"],
        ["gsys_render_state_display_face"] = ["both", "front", "back", "none"],
        ["gsys_render_state_mode"] = ["opaque", "mask", "translucent", "custom"],
        ["gsys_cube_map"] = Digits,
        ["gsys_cube_map_only"] = Digits,
        ["gsys_dynamic_depth_shadow"] = Digits,
        ["gsys_dynamic_depth_shadow_only"] = Digits,
        ["gsys_dynamic_reflection"] = Digits,
        ["gsys_static_depth_shadow"] = Digits,
        ["gsys_static_depth_shadow_only"] = Digits,
        ["r_cube_map_force"] = Digits,
        ["r_disable_bake_texture"] = Digits,
        ["r_edit_sky_occlusion"] = Digits,
        ["r_edit_sky_occlusion_force"] = Digits,
        ["r_enable_cascade_except_back"] = Digits,
        ["r_enable_cascade_only_back"] = Digits,
        ["r_enable_cascade_to_back"] = Digits,
        ["r_enable_passive_depth_shadow"] = Digits,
        ["r_far_material"] = Digits,
        ["r_indirect_water_copy_full"] = Digits,
        ["r_indirect_xlu_copy_full"] = Digits,
        ["r_nbake_cast_ao"] = Switches,
        ["r_polygon_offset_force"] = Digits,
        ["r_snapshot_target"] = Digits,
        ["uking_edit_sky_occlusion"] = Digits,
    };

    // The render infos that choose a shader program, which can only hold words a program was compiled for.
    private static readonly HashSet<string> Choosing = ["gsys_render_state_mode", "gsys_alpha_test_func", "gsys_pass", "gsys_render_state_display_face", "gsys_alpha_test_enable"];

    public static IReadOnlyList<string> Of(string renderInfo) => Known.TryGetValue(renderInfo, out string[]? words) ? words : [];

    public static bool ChoosesShader(string renderInfo) => Choosing.Contains(renderInfo);
}
