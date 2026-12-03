using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using RegentFX.Scripts.Patches;

namespace RegentFX.Scripts.Vfx.Reviewed;

/// <summary>Clip only our neutron front pass against native solid sword surfaces.</summary>
internal sealed class NeutronSwordOcclusion : IDisposable {
    private const string Container = "SpineSword/SwordBone/ScaleContainer/";
    private static WeakReference<NSovereignBladeVfx>? _localSword;
    private static readonly StringName EnabledKey="sword_enabled", UvKey="sword_uv", EyeAlphaKey="sword_eye_alpha";
    private readonly ShaderMaterial[] _materials;
    private readonly Vector3[] _uv = new Vector3[6];
    private NSovereignBladeVfx? _sword;
    private TextureRect? _outline, _hilt, _largeHilt;
    private SeekingEdgeEye? _eye;
    private Sprite2D? _eyeSurface;
    private ImageTexture? _bladeMask;
    private Texture2D? _hiltTexture, _eyeTexture;
    private bool _wasActive;
    public bool Active { get; private set; }

    // Called by the existing local-owner attachment hook, never by card logic.
    internal static void Register(NSovereignBladeVfx sword) => _localSword = new(sword);
    internal NeutronSwordOcclusion(ShaderMaterial[] materials) => _materials = materials;

    private void Bind(NSovereignBladeVfx sword) {
        _sword=sword;
        _outline=sword.GetNodeOrNull<TextureRect>(Container+"BladeOutline2");
        _hilt=sword.GetNodeOrNull<TextureRect>(Container+"Hilt");
        _largeHilt=sword.GetNodeOrNull<TextureRect>(Container+"Hilt2");
        _eye=SeekingEdgePatch.FindEye(sword);
        _eyeSurface=_eye?.GetNodeOrNull<Sprite2D>("Surface");
        _hiltTexture=null;_eyeTexture=null;
        if(_outline?.Texture is not{} texture)return;
        // One cold read per sword binding, no render target or per-frame readback.
        // The native outline is WHITE EDGES ON OPAQUE BLACK: alpha is not its hull.
        using var source=texture.GetImage();
        if(source.IsCompressed())source.Decompress();
        source.Convert(Image.Format.Rgba8);
        int w=source.GetWidth(),h=source.GetHeight();var pixels=source.GetData();
        var mask=new byte[w*h*2];
        for(int y=0;y<h;y++){
            int left=w,right=-1;
            for(int x=0;x<w;x++){
                int i=(y*w+x)*4;
                if(Math.Min(pixels[i],Math.Min(pixels[i+1],pixels[i+2]))*pixels[i+3]>=230*255){left=Math.Min(left,x);right=x;}
            }
            for(int x=0;x<w;x++){int i=(y*w+x)*2;mask[i]=255;mask[i+1]=(byte)(x>=left&&x<=right?255:0);}
        }
        using var image=Image.CreateFromData(w,h,false,Image.Format.La8,mask);
        var previous=_bladeMask;_bladeMask=ImageTexture.CreateFromImage(image);
        foreach(var material in _materials)material.SetShaderParameter("sword_blade_mask",_bladeMask);
        previous?.Dispose();
    }
    private void Map(int part,CanvasItem item,Vector2 size,Vector2 offset) {
        var map=new Transform2D(new Vector2(1/size.X,0),new Vector2(0,1/size.Y),-offset/size)*item.GetGlobalTransform().AffineInverse();
        _uv[part*2]=new(map.X.X,map.Y.X,map.Origin.X);
        _uv[part*2+1]=new(map.X.Y,map.Y.Y,map.Origin.Y);
    }
    private void MapRect(int part,TextureRect rect) {
        var size=rect.Size;var offset=Vector2.Zero;
        if(rect.StretchMode==TextureRect.StretchModeEnum.KeepAspectCentered){
            var native=rect.Texture.GetSize();size=native*Math.Min(size.X/native.X,size.Y/native.Y);offset=(rect.Size-size)/2;
        }
        Map(part,rect,size,offset);
    }
    internal void Update(NCreature actor,Node2D front,Sprite2D[] balls,Sprite2D[] glows) {
        Active=false;
        if(_localSword?.TryGetTarget(out var sword)==true&&GodotObject.IsInstanceValid(sword)&&sword.IsInsideTree()&&ReferenceEquals(sword.Card.Owner.Creature,actor.Entity)){
            if(_sword!=sword)Bind(sword);
            // Read the native state. At >=120 damage native stops changing it;
            // do not infer it from phase, size, attack, or force the sword forward.
            Active=!sword._isBehindCharacter&&sword.IsVisibleInTree()&&_bladeMask!=null&&_outline!=null&&_hilt!=null&&_largeHilt!=null&&Math.Abs(_outline.GetGlobalTransform().Determinant())>.000001f;
        }
        if(!Active&&!_wasActive)return;
        float eyeAlpha=0;
        if(Active){
            var hilt=_largeHilt!.Visible?_largeHilt:_hilt!;
            MapRect(0,_outline!);MapRect(1,hilt);
            if(_hiltTexture!=hilt.Texture){_hiltTexture=hilt.Texture;foreach(var m in _materials)m.SetShaderParameter("sword_hilt_texture",_hiltTexture);}
            if(_eye!=null&&GodotObject.IsInstanceValid(_eye)&&_eye.IsVisibleInTree()&&_eyeSurface!=null){
                var texture=(Texture2D)((ShaderMaterial)_eyeSurface.Material).GetShaderParameter(_eye.HasCurvedRays?"eye_static_advanced":"eye_static");
                if(_eyeTexture!=texture){_eyeTexture=texture;foreach(var m in _materials)m.SetShaderParameter("sword_eye_texture",texture);}
                Map(2,_eyeSurface,texture.GetSize(),_eyeSurface.Offset);eyeAlpha=_eye.AppearanceAlpha;
            }
        }
        for(int i=0;i<_materials.Length;i++){
            bool frontPart=i<3||(i<6?balls[i-3]:glows[i-6]).GetParent()==front;
            var material=_materials[i];material.SetShaderParameter(EnabledKey,Active&&frontPart);
            if(Active&&frontPart){material.SetShaderParameter(UvKey,_uv);material.SetShaderParameter(EyeAlphaKey,eyeAlpha);}
        }
        _wasActive=Active;
    }
    public void Dispose(){_bladeMask?.Dispose();_bladeMask=null;_sword=null;}
}
