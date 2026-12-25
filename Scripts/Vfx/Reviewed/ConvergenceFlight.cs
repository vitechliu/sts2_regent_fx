using MegaCrit.Sts2.Core.Helpers;
using System.Text.Json;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace RegentFX.Scripts.Vfx.Reviewed;

public partial class ConvergenceFlight : Node2D {
    private sealed class Data { public float Arrival{get;set;} public float[][][] Paths{get;set;}=[];public float[] Clock{get;set;}=[];public JsonElement[][] Particles{get;set;}=[]; }
    private readonly record struct Particle(Vector2 P,int Layer,float Angle,float Size,float Stretch,float Alpha,int Index,float Merge);
    private static Data? _data;
    private static Particle[][] _particles=[];
    private static (Data, Particle[][]) DecodeAnimation() {
        _ = FlatMotion.Data;
        var data = VisualAssets.DecodeAnimation<Data>("convergence");
        var particles = data.Particles.Select(frame => frame.Select(p => new Particle(
            new(p[1].GetSingle(), p[2].GetSingle()), p[3].GetSingle() >= 0 ? 1 : 0, p[4].GetSingle(),
            p[5].GetSingle(), p[6].GetSingle(), p[7].GetSingle(), p[8].GetInt32(), p[9].GetSingle()
        )).ToArray()).ToArray();
        data.Particles = [];
        return (data, particles);
    }

    internal static async Task PreloadAsync() {
        if (_data == null) {
            (_data, _particles) = await Task.Run(DecodeAnimation);
        }
        LoadResources();
    }

    private static void LoadResources() {
        if (_data == null) (_data, _particles) = DecodeAnimation();
        VisualAssets.Texture("res://RegentFX/images/star_trail.png");
        VisualAssets.Shader("ribbon-edge");
    }
    private static readonly Color[][] Palette=[[new("f7f7ff"),new("dff3fd"),new("207cfd"),new("6d3fdf")],[new("f8d7ff"),new("d89cdd"),new("ab56c3"),new("681a64")]];
    private static readonly Color[] Merged=[new("fffaff"),new("e4e6ff"),new("9aaff5"),new("8757bd")];
    private static readonly Color Highlight=new("f2f5ff");
    private static readonly string ToggleKey=Cards.CardFX.GetToggleKey(typeof(Cards.Convergence));
    private readonly Node2D[] _layers=[new(){Name="ConvergenceRear"},new(){Name="ConvergenceFront",ZIndex=4}];
    private readonly VisualMesh[] _ribbons=new VisualMesh[2],_stars=new VisualMesh[2];
    private readonly int[] _layerAt=new int[146];
    private readonly float[] _cut=new float[146];
    private readonly Vector2[] _points=new Vector2[146];private readonly float[] _widths=new float[146],_u=new float[146],_fade=new float[146];
    private float _age,_scale=1;private NCreature _actor=null!;private Transform2D _transform;
    public float Age=>_age;
    internal void Initialize(NCreature actor,NCombatRoom room){
        LoadResources();_actor=actor;ProcessPriority=101;
        UpdateAnchor();
        for(int i=0;i<2;i++){
            room.BackCombatVfxContainer.AddChildSafely(_layers[i]);_layers[i].GlobalTransform=_transform;
            // A crossing produces at most ONE quad on each side, per segment.
            _ribbons[i]=new(_layers[i],"ConvergenceBands",2*3*146*6,material:new ShaderMaterial{Shader=VisualAssets.Shader("ribbon-edge")});
            _stars[i]=new(_layers[i],"ConvergenceStarTrail",(_particles.Max(frame=>frame.Length)+2)*6,VisualAssets.Texture("res://RegentFX/images/star_trail.png"));
        }
        room.BackCombatVfxContainer.MoveChild(_layers[0],0);
    }
    private static float Smooth(float x)=>VisualAssets.Smooth(x);
    private void UpdateAnchor(){
        // Authoring already contains the finger-led gesture. Runtime follows the
        // owner like StarRingController, independent of a skin's bones/hand pose.
        _scale=MathF.Max(.0001f,MathF.Abs(_actor.Visuals.Scale.X));
        _transform=_actor.GetGlobalTransform();
        _transform.Origin+=_transform.BasisXform(new(0,-20*_scale));
    }
    private static Vector2 Point(int i,float time){float at=MathF.Max(0,time)*240;int n=Math.Min(_data!.Paths[i].Length-2,(int)at);var a=_data.Paths[i][n];var b=_data.Paths[i][n+1];float f=at-n;return new(Mathf.Lerp(a[0],b[0],f),Mathf.Lerp(a[1],b[1],f));}
    public override void _Process(double delta){
        if (IsQueuedForDeletion()) return;
        _age+=(float)delta;if(_age>=2.5f||!GodotObject.IsInstanceValid(_actor)||!_actor.IsInsideTree()||_actor.Entity.IsDead||!Setting.CanShowEffects(_actor.Entity.Player)||!Setting.ToggleEnabled(ToggleKey)){QueueFree();return;}
        UpdateAnchor();foreach(var layer in _layers)layer.GlobalTransform=_transform;
        float at=_age*240;int idx=Math.Min(_data!.Clock.Length-2,(int)at);float time=Mathf.Lerp(_data.Clock[idx],_data.Clock[idx+1],at-idx);
        foreach(var mesh in _ribbons)mesh.Clear();foreach(var mesh in _stars)mesh.Clear();
        float blend=Smooth((time-.30f-1.45f)/.75f),arrival=_data.Arrival;
        for(int strand=0;strand<2;strand++){
            float start=.02f+strand*.025f,last=MathF.Min(time,arrival),first=MathF.Max(start,time-.6f);if(last<=first)continue;
            float growth=Smooth((time-.1f-strand*.015f)/.28f),body=Mathf.Lerp(strand==0?5.2f:3.5f,21*.34f/.714f,growth),closing=Smooth((time-arrival+.18f)/.18f),residue=Smooth((time-arrival)/.5f);
            int n=Math.Min(145,Math.Max(2,(int)MathF.Ceiling((last-first)*240)));float distance=0;
            // Walk the authored switch times from the head to the tail once.
            var cuts=FlatMotion.Data.Crossings[strand];
            int cursor=cuts.Length;
            for(int j=0;j<=n;j++){
                float born=Mathf.Lerp(last,first,j/(float)n),age=time-born,u=Mathf.Clamp(age/.6f,0,1);var p=Point(strand,born);p.X*=_scale;p.Y*=_scale;
                while(cursor>0&&born<cuts[cursor-1])cursor--;
                _layerAt[j]=1-(cursor&1);
                if(j>0&&_layerAt[j]!=_layerAt[j-1])
                    _cut[j-1]=Mathf.Clamp((last-cuts[cursor])*n/(last-first)-(j-1),0,1);
                float release=strand==0?.14f:.155f;
                if(born<=release){var a=Point(strand,born-.0001f);var b=Point(strand,born+.0001f);var normal=new Vector2(-(b.Y-a.Y),b.X-a.X).Normalized();var offset=normal*(strand==0?-2.2f:2.2f)*_scale*Smooth(age/.025f)*Smooth((release-born)/.025f);p.X+=offset.X;p.Y+=offset.Y;}
                if(j>0)distance+=new Vector2(p.X-_points[j-1].X,p.Y-_points[j-1].Y).Length();
                float fade=Mathf.Lerp(1,Smooth(distance/(Mathf.Lerp(50,110,residue)*_scale)),closing);
                _points[j]=p;_u[j]=u;_fade[j]=fade;_widths[j]=j==n?0:body*(.3f+.7f*MathF.Pow(MathF.Sin(MathF.PI*u),.65f))*MathF.Pow(1-u,.7f)*_scale*fade*(1-.7f*residue);
            }
            float opacity=Smooth((time-start)/.045f)*(1-Smooth((time-arrival)/.58f))*(strand==1?1-Smooth((time-2.2f)/.6f):1);
            for(int pass=0;pass<3;pass++){
                float width=pass==0?44f/21:pass==1?1:3.7f/21,alpha=opacity*(pass==0?.13f*growth:pass==1?1:.55f*growth);
                for(int j=0;j<n;j++){
                    Vector2 P(int k)=>new(_points[k].X,_points[k].Y);
                    var a=P(j);var b=P(j+1);var normal=(P(Math.Min(n,j+1))-P(Math.Max(0,j-1))).Orthogonal().Normalized();var next=(P(Math.Min(n,j+2))-P(j)).Orthogonal().Normalized();
                    var a0=a-normal*_widths[j]*width/2;var a1=a+normal*_widths[j]*width/2;var b0=b-next*_widths[j+1]*width/2;var b1=b+next*_widths[j+1]*width/2;
                    Color ColorAt(float u,float fade){float c=u*3;int k=Math.Min(2,(int)c);Color C(int l)=>pass==2?(l==0?Colors.White:l==1?Highlight:Palette[strand][l-1].Lerp(Merged[l-1],blend)):Palette[strand][l].Lerp(Merged[l],blend);var rgb=C(k).Lerp(C(k+1),c-k);rgb.A=alpha*fade;return rgb;}
                    var ca=ColorAt(_u[j],_fade[j]);var cb=ColorAt(_u[j+1],_fade[j+1]);int from=_layerAt[j],to=_layerAt[j+1];
                    if(from==to)_ribbons[from].Quad(a0,a1,b0,b1,ca,cb);
                    else{float f=_cut[j];var c0=a0.Lerp(b0,f);var c1=a1.Lerp(b1,f);var cc=ca.Lerp(cb,f);_ribbons[from].Quad(a0,a1,c0,c1,ca,cc);_ribbons[to].Quad(c0,c1,b0,b1,cc,cb);}
                }
            }
            if(closing<1){var p=_points[0];var center=new Vector2(p.X,p.Y);float r=(strand==0?8:6)*_scale/2;var c=Colors.White;c.A=opacity*.8f*(1-closing);_stars[_layerAt[0]].Quad(center+new Vector2(-r,-r),center+new Vector2(r,-r),center+new Vector2(-r,r),center+new Vector2(r,r),c,c);}
        }
        int frame=Math.Min(_particles.Length-1,(int)(_age*60));foreach(var p in _particles[frame]){
            var c=Palette[p.Index][1].Lerp(Merged[1],p.Merge);c.A=p.Alpha;var center=p.P*_scale;var x=Vector2.FromAngle(p.Angle)*(p.Size*_scale*p.Stretch/2);var y=x.Orthogonal().Normalized()*p.Size*_scale/2;
            _stars[p.Layer].Quad(center-x-y,center+x-y,center-x+y,center+x+y,c,c);
        }
        foreach(var mesh in _ribbons)mesh.Commit();foreach(var mesh in _stars)mesh.Commit();
    }
    public override void _ExitTree(){foreach(var m in _ribbons)m?.Dispose();foreach(var m in _stars)m?.Dispose();foreach(var l in _layers)if(GodotObject.IsInstanceValid(l))l.QueueFree();}
}
