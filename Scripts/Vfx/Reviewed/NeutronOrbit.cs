using MegaCrit.Sts2.Core.Helpers;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Forms;

namespace RegentFX.Scripts.Vfx.Reviewed;

public partial class NeutronOrbit : Node2D {
    private sealed class Part { public float[] Positions { get; set; } = []; public float[] Uvs { get; set; } = []; public float Alpha { get; set; } }
    private sealed class Loop { public float Duration { get; set; } public Part[] Samples { get; set; } = []; }
    private sealed class OrbData { public Loop Frost { get; set; } = new(); public Loop Glass { get; set; } = new(); }
    private static OrbData? _data;
    private const string NativeOrbAtlas="res://animations/ui/combat/orbs/defect_orbs.png";
    internal static async Task PreloadAsync() {
        if (_data == null) {
            _data = await Task.Run(() => {
                _ = FlatMotion.Data;
                return VisualAssets.DecodeAnimation<OrbData>("orb");
            });
        }
        LoadResources();
    }

    private static void LoadResources() {
        _ = FlatMotion.Data;
        _data ??= VisualAssets.DecodeAnimation<OrbData>("orb");
        VisualAssets.Texture(NativeOrbAtlas);
        VisualAssets.Texture("res://RegentFX/images/glow.png");
        VisualAssets.Shader("orb");
        VisualAssets.Shader("orbit");
        VisualAssets.Shader("orb-glow");
    }
    private readonly Node2D[] _layers = [new() { Name="NeutronRear" },new() { Name="NeutronFront",ZIndex=1 }];
    private readonly VisualMesh[,] _tracks = new VisualMesh[2,3];
    private readonly ShaderMaterial[,] _trackMaterials = new ShaderMaterial[2,3];
    private readonly ShaderMaterial[] _glowMaterials = new ShaderMaterial[3];
    private readonly Sprite2D[] _balls = new Sprite2D[3], _glows = new Sprite2D[3];
    private readonly ShaderMaterial[] _ballMaterials = new ShaderMaterial[3];
    private readonly Vector4[] _ballPositions = new Vector4[3];
    private readonly Vector4[] _ellipseInverse = new Vector4[3];
    private readonly Vector2[,] _points = new Vector2[3,145];
    private readonly float[,] _tints = new float[3,145];
    private readonly int[,] _sides = new int[3,145];
    private readonly Color[] _ballColors = new Color[3];
    private NCreature _actor = null!;
    private Control _backVfx = null!;
    private NeutronSwordOcclusion? _swordOcclusion;
    private NeutronOrbitProfile _profile=NeutronOrbitProfile.Default;
    private float _age;
    private bool _visibleLast;
    private static readonly float[] Directions=[1,-1,-1], Phases=[MathF.PI,.38f,0], Offsets=[0,2.17f,4.61f];
    private static readonly Color FarColor=new("5e80a2"), MidColor=new("9ee2ff"), NearColor=new("f5ffff");
    private static readonly string ToggleKey=Cards.CardFX.GetToggleKey(typeof(Cards.NeutronAegis));
    private static readonly StringName BallsKey="balls", OpacitiesKey="ball_opacities", TintKey="tint", EllipseKey="ellipse_inverse", CenterKey="center", ExtentKey="extent", WidthKey="width_scale";
    private static readonly StringName[] CoreKeys=["core_origin","core_inverse","core_uv","core_uv_axes","core_alpha"], SpeckKeys=["speck_origin","speck_inverse","speck_uv","speck_uv_axes","speck_alpha"];
    public float Age=>_age;
    public bool Active=>_layers[0].Visible;
    public string ProfileName=>_profile.Name;
    public float BaseRadius=>_profile.Radius;
    internal void Initialize(NCreature actor, NCombatRoom room) {
        LoadResources(); _actor=actor;_backVfx=room.BackCombatVfxContainer;_profile=NeutronOrbitProfile.Resolve(actor);
        ProcessPriority=101; // after the native sword and its eye attachment
        foreach(var layer in _layers)room.BackCombatVfxContainer.AddChildSafely(layer);
        room.BackCombatVfxContainer.MoveChild(_layers[0],0);
        var glowTexture=VisualAssets.Texture("res://RegentFX/images/glow.png");
        for(int i=0;i<3;i++){
            _glowMaterials[i]=new ShaderMaterial{Shader=VisualAssets.Shader("orb-glow")};
            _glows[i]=new(){Name="NeutronGlow",Texture=glowTexture,Material=_glowMaterials[i]};_layers[0].AddChildSafely(_glows[i]);
            for(int side=0;side<2;side++){
                var material=new ShaderMaterial{Shader=VisualAssets.Shader("orbit")};material.SetShaderParameter("front_layer",side);material.SetShaderParameter("own_ball",i);
                _trackMaterials[side,i]=material;
                _tracks[side,i]=new(_layers[side],"NeutronTrack"+i,144*6,material:material);
            }
            var orb=new ShaderMaterial{Shader=VisualAssets.Shader("orb")};orb.SetShaderParameter("native_atlas",VisualAssets.Texture(NativeOrbAtlas));_ballMaterials[i]=orb;
            _balls[i]=new(){Name="NeutronOrb"+i,Texture=glowTexture,Material=orb};_layers[0].AddChildSafely(_balls[i]);
        }
        _swordOcclusion=new(actor, [_trackMaterials[1,0],_trackMaterials[1,1],_trackMaterials[1,2],.._ballMaterials,.._glowMaterials]);
    }
    private static float Bounce(float age) { float x=Mathf.Clamp(age/.32f,0,1)-1;return 1+4.4f*x*x*x+3.4f*x*x; }
    private static Color ColorAt(float d,float brightness){
        var c=d<0?FarColor.Lerp(MidColor,VisualAssets.Smooth(d+1)):MidColor.Lerp(NearColor,VisualAssets.Smooth(d));
        // Orbital phase changes the material color, not its opacity. A translucent
        // sphere/ribbon lets native form rays shine through and appears to blink.
        return new(c.R*brightness,c.G*brightness,c.B*brightness,1);
    }
    private void UpdateRearLayer() {
        var visuals=_actor.Visuals;
        var forms=visuals.GetNodeOrNull<Control>("%FormVfx");
        bool hasVoid=false;
        if(forms!=null)for(int i=0;i<forms.GetChildCount();i++)if(forms.GetChild(i) is NVoidFormVfx){hasVoid=true;break;}
        var rear=_layers[0];
        if(hasVoid){
            // Own sibling after FormVfx, before the native body. Never attach
            // inside FormVfx: native form replacement frees all its children.
            if(rear.GetParent()!=visuals)rear.Reparent(visuals,false);
            int index=forms!.GetIndex();
            if(rear.GetIndex()!=index+1)visuals.MoveChild(rear,rear.GetIndex()<index?index:index+1);
        }else if(rear.GetParent()!=_backVfx){
            rear.Reparent(_backVfx,false);_backVfx.MoveChild(rear,0);
        }
    }
    public override void _Process(double delta) {
        if (IsQueuedForDeletion()) return;
        if(!GodotObject.IsInstanceValid(_actor)||!_actor.IsInsideTree()||_actor.Entity.IsDead||NCombatRoom.Instance==null||!MegaCrit.Sts2.Core.Combat.CombatManager.Instance.IsInProgress){QueueFree();return;}
        bool enabled=Setting.CanShowEffects(_actor.Entity.Player) && Setting.ToggleEnabled(ToggleKey);
        foreach(var layer in _layers)layer.Visible=enabled;
        if(!enabled){_visibleLast=false;return;}
        UpdateRearLayer();
        if(!_visibleLast)_age=0;_visibleLast=true;_age+=(float)delta;
        float scale=MathF.Max(.0001f,MathF.Abs(_actor.Visuals.Scale.X)),radius=_profile.Radius*scale;
        // Same owner anchor as StarRingController: current creature transform
        // and visual scale. Skins need no Regent-specific skeleton or bones.
        var transform=_actor.GetGlobalTransform();
        transform.Origin+=transform.BasisXform(new Vector2(0,-180*scale));
        foreach(var layer in _layers)layer.GlobalTransform=transform;
        for(int i=0;i<3;i++){
            int profile=_profile==NeutronOrbitProfile.Default?0:3;
            var pose=FlatMotion.Sample(FlatMotion.Data.Orbits[profile+i],_age/18,6);
            float phase=_age*MathF.Tau/12*Directions[i]+Phases[i];
            var bx=pose.U*radius;var by=pose.V*radius;
            Vector2 Point(float angle)=>bx*MathF.Cos(angle)+by*MathF.Sin(angle);
            float Tint(float angle)=>MathF.Sin(angle-pose.Seam)*pose.Tint;
            var p=Point(phase);
            float tint=Tint(phase);
            float det=bx.X*by.Y-bx.Y*by.X;
            _ellipseInverse[i]=new Vector4(by.Y,-by.X,-bx.Y,bx.X)/det;
            float birth=_age-i*.045f,bounce=birth<0?0:Bounce(birth),r=17*scale*(.94f+.12f*VisualAssets.Smooth((tint+1)/2))*bounce;
            float brightness=.95f+.05f*MathF.Sin((_age-i*4)*MathF.Tau/12);
            _ballColors[i]=ColorAt(tint,brightness);_ballPositions[i]=new(p.X,p.Y,r,tint>0?1:0);
            var ball=_balls[i];var layer=_layers[tint>0?1:0];if(ball.GetParent()!=layer)ball.Reparent(layer,false);layer.MoveChild(ball,layer.GetChildCount()-1);
            ball.Position=new(p.X,p.Y);ball.Scale=Vector2.One*r*2/ball.Texture.GetWidth();ball.Visible=r>.01f;_ballMaterials[i].SetShaderParameter(TintKey,_ballColors[i]);
            Animate(_ballMaterials[i],CoreKeys,_data!.Frost,_age+Offsets[i]);Animate(_ballMaterials[i],SpeckKeys,_data.Glass,_age+Offsets[i]);
            float glowOpacity=.6f+.4f*VisualAssets.Smooth((tint+1)/2);
            var glow=_glows[i];if(glow.GetParent()!=layer)glow.Reparent(layer,false);layer.MoveChild(glow,0);glow.Position=ball.Position;glow.Scale=Vector2.One*r/17;glow.Modulate=new Color(1,1,1,glowOpacity*brightness);glow.Visible=ball.Visible;
            // The disk and ribbon exclude glow through the glow mask below.
            float reveal=1-MathF.Pow(1-Mathf.Clamp(birth/.24f,0,1),3);
            for(int j=0;j<=144;j++){
                float angle=phase-MathF.PI*reveal+MathF.Tau*reveal*j/144;
                _points[i,j]=Point(angle);
                _tints[i,j]=Tint(angle);
                _sides[i,j]=_tints[i,j]>=0?1:0;
            }
        }
        for(int i=0;i<3;i++){
            var mat=_glowMaterials[i];mat.SetShaderParameter(BallsKey,_ballPositions);mat.SetShaderParameter(EllipseKey,_ellipseInverse);mat.SetShaderParameter(CenterKey,_glows[i].Position);mat.SetShaderParameter(ExtentKey,_glows[i].Texture.GetSize()*_glows[i].Scale);mat.SetShaderParameter(WidthKey,scale);
        }
        for(int i=0;i<3;i++){
            for(int side=0;side<2;side++){
                _tracks[side,i].Clear();
                var material=_trackMaterials[side,i];
                material.SetShaderParameter(BallsKey,_ballPositions);
                material.SetShaderParameter(OpacitiesKey,Vector3.One);
            }
            var ball=_ballPositions[i];
            float bounce=Bounce(_age-i*.045f),brightness=.95f+.05f*MathF.Sin((_age-i*4)*MathF.Tau/12);
            (Vector2 L,Vector2 R,Color Tint) Edge(int j){
                var p=_points[i,j];
                var n=(_points[i,Math.Min(144,j+1)]-_points[i,Math.Max(0,j-1)]).Orthogonal().Normalized();
                float v=_tints[i,j],w=(3+2.4f*VisualAssets.Smooth(v))*scale*bounce/2;
                float d=p.DistanceTo(new(ball.X,ball.Y));
                var c=_ballColors[i].Lerp(ColorAt(v,brightness),VisualAssets.Smooth((d-ball.Z*2.4f)/MathF.Max(.01f,ball.Z*2.8f)));
                return (p-n*w,p+n*w,c);
            }
            var a=Edge(0);
            if(_age>=i*.045f)for(int j=0;j<144;j++){
                var b=Edge(j+1);
                int from=_sides[i,j],to=_sides[i,j+1];
                // Normal spans have a constant layer ID. Only the two seams
                // interpolate a local cut; the disk may straddle either seam.
                float left=from==1?1:-1,right=left;
                if(from!=to){
                    float f=_tints[i,j]/(_tints[i,j]-_tints[i,j+1]);
                    right=-left*(1-f);left*=f;
                }
                void Emit(VisualMesh mesh){
                    mesh.Vertex(a.L,a.Tint,new(0,left));mesh.Vertex(a.R,a.Tint,new(1,left));mesh.Vertex(b.L,b.Tint,new(0,right));
                    mesh.Vertex(b.L,b.Tint,new(0,right));mesh.Vertex(a.R,a.Tint,new(1,left));mesh.Vertex(b.R,b.Tint,new(1,right));
                }
                Emit(_tracks[from,i]);
                if(from!=to||(from!=(int)ball.W&&TouchesDisk(a.L,a.R,b.L,b.R,ball)))Emit(_tracks[1-from,i]);
                a=b;
            }
            _tracks[0,i].Commit();_tracks[1,i].Commit();
        }
        _swordOcclusion?.Update(_layers[1],_balls,_glows);
    }
    private static bool TouchesDisk(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Vector4 ball){
        static float Min(float a,float b,float c,float d)=>MathF.Min(MathF.Min(a,b),MathF.Min(c,d));
        float r=ball.Z+1.01f;
        return Min(a.X,b.X,c.X,d.X)<=ball.X+r&&Min(-a.X,-b.X,-c.X,-d.X)<=r-ball.X
            &&Min(a.Y,b.Y,c.Y,d.Y)<=ball.Y+r&&Min(-a.Y,-b.Y,-c.Y,-d.Y)<=r-ball.Y;
    }
    private static void Animate(ShaderMaterial material,StringName[] keys,Loop loop,float t){
        float at=t%loop.Duration*60;int index=Math.Min(loop.Samples.Length-2,(int)at);float f=at-index;var a=loop.Samples[index];var b=loop.Samples[index+1];
        Vector2 P(int n)=>new(Mathf.Lerp(a.Positions[n],b.Positions[n],f),Mathf.Lerp(a.Positions[n+1],b.Positions[n+1],f));
        var p0=P(0);var x=P(2)-p0;var y=P(6)-p0;float det=x.Cross(y);
        material.SetShaderParameter(keys[0],p0);material.SetShaderParameter(keys[1],new Vector4(y.Y,-y.X,-x.Y,x.X)/det);
        var uv=a.Uvs;material.SetShaderParameter(keys[2],new Vector2(uv[0],uv[1]));material.SetShaderParameter(keys[3],new Vector4(uv[2]-uv[0],uv[3]-uv[1],uv[6]-uv[0],uv[7]-uv[1]));material.SetShaderParameter(keys[4],Mathf.Lerp(a.Alpha,b.Alpha,f));
    }
    public override void _ExitTree(){
        _swordOcclusion?.Dispose();
        foreach(var mesh in _tracks)mesh?.Dispose();
        foreach(var sprite in _balls.Concat(_glows))if(GodotObject.IsInstanceValid(sprite)){var material=sprite.Material;sprite.Material=null;material?.Dispose();}
        foreach(var layer in _layers)if(GodotObject.IsInstanceValid(layer))layer.QueueFree();
    }
}
