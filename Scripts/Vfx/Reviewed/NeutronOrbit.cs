using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace RegentFX.Scripts.Vfx.Reviewed;

public partial class NeutronOrbit : Node2D {
    private sealed class Part { public float[] Positions { get; set; } = []; public float[] Uvs { get; set; } = []; public float Alpha { get; set; } }
    private sealed class Loop { public float Duration { get; set; } public Part[] Samples { get; set; } = []; }
    private sealed class OrbData { public Loop Frost { get; set; } = new(); public Loop Glass { get; set; } = new(); }
    private static OrbData? _data;
    private const string NativeOrbAtlas="res://animations/ui/combat/orbs/defect_orbs.png";
    internal static async Task PreloadAsync() {
        if (_data == null) {
            var bytes = VisualAssets.ReadAnimation("orb");
            _data = await Task.Run(() => VisualAssets.Decode<OrbData>(bytes));
        }
        LoadResources();
    }

    private static void LoadResources() {
        _data ??= VisualAssets.Decode<OrbData>(VisualAssets.ReadAnimation("orb"));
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
    private readonly float[,] _depths = new float[3,145];
    private readonly Color[] _ballColors = new Color[3];
    private NCreature _actor = null!;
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
        LoadResources(); _actor=actor;_profile=NeutronOrbitProfile.Resolve(actor);
        ProcessPriority=101; // after the native sword and its eye attachment
        foreach(var layer in _layers)room.BackCombatVfxContainer.AddChild(layer);
        room.BackCombatVfxContainer.MoveChild(_layers[0],0);
        var glowTexture=VisualAssets.Texture("res://RegentFX/images/glow.png");
        for(int i=0;i<3;i++){
            _glowMaterials[i]=new ShaderMaterial{Shader=VisualAssets.Shader("orb-glow")};
            _glows[i]=new(){Name="NeutronGlow",Texture=glowTexture,Material=_glowMaterials[i]};_layers[0].AddChild(_glows[i]);
            for(int side=0;side<2;side++){
                var material=new ShaderMaterial{Shader=VisualAssets.Shader("orbit")};material.SetShaderParameter("front_layer",side);material.SetShaderParameter("own_ball",i);
                _trackMaterials[side,i]=material;
                _tracks[side,i]=new(_layers[side],"NeutronTrack"+i,144*6,material:material);
            }
            var orb=new ShaderMaterial{Shader=VisualAssets.Shader("orb")};orb.SetShaderParameter("native_atlas",VisualAssets.Texture(NativeOrbAtlas));_ballMaterials[i]=orb;
            _balls[i]=new(){Name="NeutronOrb"+i,Texture=glowTexture,Material=orb};_layers[0].AddChild(_balls[i]);
        }
        _swordOcclusion=new(actor, [_trackMaterials[1,0],_trackMaterials[1,1],_trackMaterials[1,2],.._ballMaterials,.._glowMaterials]);
    }
    private Vector3 Point(int track,float phase,float radius) {
        float a=Mathf.DegToRad(_profile.Angles[track]),b=_profile.Ratios[track],c=MathF.Cos(phase),s=MathF.Sin(phase),ca=MathF.Cos(a),sa=MathF.Sin(a);
        float x=-radius*(ca*c-sa*b*s),y=radius*(sa*c+ca*b*s),z=radius*MathF.Sqrt(1-b*b)*s;
        float yaw=Mathf.DegToRad(_profile.YawDegrees)*MathF.Sin(_age*MathF.Tau/18),cy=MathF.Cos(yaw),sy=MathF.Sin(yaw);
        return new(x*cy+z*sy,y,z*cy-x*sy);
    }
    private static float Bounce(float age) { float x=Mathf.Clamp(age/.32f,0,1)-1;return 1+4.4f*x*x*x+3.4f*x*x; }
    private static Color ColorAt(float z,float radius,float brightness){
        float d=Mathf.Clamp(z/radius,-1,1);var c=d<0?FarColor.Lerp(MidColor,VisualAssets.Smooth(d+1)):MidColor.Lerp(NearColor,VisualAssets.Smooth(d));
        return new(c.R*brightness,c.G*brightness,c.B*brightness,.6f+.4f*VisualAssets.Smooth((d+1)/2));
    }
    public override void _Process(double delta) {
        if(!GodotObject.IsInstanceValid(_actor)||!_actor.IsInsideTree()||_actor.Entity.IsDead||NCombatRoom.Instance==null||!MegaCrit.Sts2.Core.Combat.CombatManager.Instance.IsInProgress){QueueFree();return;}
        bool enabled=Setting.CanShowEffects(_actor.Entity.Player) && Setting.ToggleEnabled(ToggleKey);
        foreach(var layer in _layers)layer.Visible=enabled;
        if(!enabled){_visibleLast=false;return;}
        if(!_visibleLast)_age=0;_visibleLast=true;_age+=(float)delta;
        float scale=MathF.Max(.0001f,MathF.Abs(_actor.Visuals.Scale.X)),radius=_profile.Radius*scale;
        // Same owner anchor as StarRingController: current creature transform
        // and visual scale. Skins need no Regent-specific skeleton or bones.
        var transform=_actor.GetGlobalTransform();
        transform.Origin+=transform.BasisXform(new Vector2(0,-180*scale));
        foreach(var layer in _layers)layer.GlobalTransform=transform;
        for(int i=0;i<3;i++){
            var p=Point(i,_age*MathF.Tau/12*Directions[i]+Phases[i],radius);
            var bx=Point(i,0,radius);var by=Point(i,MathF.PI/2,radius);float det=bx.X*by.Y-bx.Y*by.X;
            _ellipseInverse[i]=new Vector4(by.Y,-by.X,-bx.Y,bx.X)/det;
            float birth=_age-i*.045f,bounce=birth<0?0:Bounce(birth),r=17*scale*(.94f+.12f*VisualAssets.Smooth((p.Z/radius+1)/2))*bounce;
            float brightness=.95f+.05f*MathF.Sin((_age-i*4)*MathF.Tau/12);
            _ballColors[i]=ColorAt(p.Z,radius,brightness);_ballPositions[i]=new(p.X,p.Y,r,p.Z>0?1:0);
            var ball=_balls[i];var layer=_layers[p.Z>0?1:0];if(ball.GetParent()!=layer)ball.Reparent(layer,false);layer.MoveChild(ball,layer.GetChildCount()-1);
            ball.Position=new(p.X,p.Y);ball.Scale=Vector2.One*r*2/ball.Texture.GetWidth();ball.Visible=r>.01f;_ballMaterials[i].SetShaderParameter(TintKey,_ballColors[i]);
            Animate(_ballMaterials[i],CoreKeys,_data!.Frost,_age+Offsets[i]);Animate(_ballMaterials[i],SpeckKeys,_data.Glass,_age+Offsets[i]);
            var glow=_glows[i];if(glow.GetParent()!=layer)glow.Reparent(layer,false);layer.MoveChild(glow,0);glow.Position=ball.Position;glow.Scale=Vector2.One*r/17;glow.Modulate=new Color(1,1,1,_ballColors[i].A*brightness);glow.Visible=ball.Visible;
            // The disk and ribbon exclude glow through the glow mask below.
            float reveal=1-MathF.Pow(1-Mathf.Clamp(birth/.24f,0,1),3),phase=_age*MathF.Tau/12*Directions[i]+Phases[i];
            for(int j=0;j<=144;j++){var q=Point(i,phase-MathF.PI*reveal+MathF.Tau*reveal*j/144,radius);_points[i,j]=new(q.X,q.Y);_depths[i,j]=q.Z;}
        }
        for(int i=0;i<3;i++){
            var mat=_glowMaterials[i];mat.SetShaderParameter(BallsKey,_ballPositions);mat.SetShaderParameter(EllipseKey,_ellipseInverse);mat.SetShaderParameter(CenterKey,_glows[i].Position);mat.SetShaderParameter(ExtentKey,_glows[i].Texture.GetSize()*_glows[i].Scale);mat.SetShaderParameter(WidthKey,scale);
        }
        for(int i=0;i<3;i++)for(int side=0;side<2;side++){
            var mesh=_tracks[side,i];mesh.Clear();var material=_trackMaterials[side,i];material.SetShaderParameter(BallsKey,_ballPositions);
            material.SetShaderParameter(OpacitiesKey,new Vector3(_ballColors[0].A,_ballColors[1].A,_ballColors[2].A));
            float bounce=Bounce(_age-i*.045f),brightness=.95f+.05f*MathF.Sin((_age-i*4)*MathF.Tau/12);
            if(_age>=i*.045f)for(int j=0;j<144;j++){
                var a=_points[i,j];var b=_points[i,j+1];var before=_points[i,Math.Max(0,j-1)];var after=_points[i,Math.Min(144,j+2)];
                var n=(b-before).Orthogonal().Normalized();var nn=(after-a).Orthogonal().Normalized();float z=_depths[i,j],zz=_depths[i,j+1];
                float w=(3+2.4f*VisualAssets.Smooth(z/radius))*scale*bounce/2,ww=(3+2.4f*VisualAssets.Smooth(zz/radius))*scale*bounce/2;
                Color Tint(Vector2 point,float depth){var ball=_ballPositions[i];float d=point.DistanceTo(new(ball.X,ball.Y));return _ballColors[i].Lerp(ColorAt(depth,radius,brightness),VisualAssets.Smooth((d-ball.Z*2.4f)/MathF.Max(.01f,ball.Z*2.8f)));}
                var ca=Tint(a,z);var cb=Tint(b,zz);
                mesh.Vertex(a-n*w,ca,new(0,z));mesh.Vertex(a+n*w,ca,new(1,z));mesh.Vertex(b-nn*ww,cb,new(0,zz));
                mesh.Vertex(b-nn*ww,cb,new(0,zz));mesh.Vertex(a+n*w,ca,new(1,z));mesh.Vertex(b+nn*ww,cb,new(1,zz));
            }
            mesh.Commit();
        }
        _swordOcclusion?.Update(_layers[1],_balls,_glows);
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
