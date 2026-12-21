using Godot;
using IronCoffin.Core;

namespace IronCoffin.UI;

/// <summary>The CRT Post-FX layer (Options > Display). Sits above every other layer and ignores the mouse.</summary>
public partial class CrtOverlay : CanvasLayer
{
    ColorRect _rect;
    ShaderMaterial _mat;

    public override void _Ready()
    {
        Layer = 100;
        ProcessMode = ProcessModeEnum.Always;
        _mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/crt_overlay.gdshader") };
        _rect = UiKit.FullRect(new ColorRect { Material = _mat, Color = Colors.White });
        AddChild(_rect);
        Settings.Changed += Apply;
        Apply();
    }

    public override void _ExitTree() => Settings.Changed -= Apply;

    public bool Showing => _rect.Visible;
    public float Scanlines => (float)_mat.GetShaderParameter("scanlines");

    void Apply()
    {
        _rect.Visible = Settings.Crt;
        _mat.SetShaderParameter("scanlines", Settings.Scanlines);
        _mat.SetShaderParameter("flicker", Settings.Flicker);
    }
}
