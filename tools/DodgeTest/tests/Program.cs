using System;
using System.Numerics;
using OverhaulDodgeTest;
int count = 0;
void Check(bool ok, string name)
{
    if (!ok) throw new Exception(name);
    count++;
}
Check(Dodge.PauseController(false,true,false,false),"block jump even on cooldown");
Check(Dodge.PauseController(true,false,false,false),"pause walking at takeoff");
Check(Dodge.PauseController(true,false,true,true),"keep paused after releasing Space");
Check(!Dodge.PauseController(false,false,true,true),"resume after landing");
Check(!Dodge.PauseController(true,true,true,false),"respect existing controller lock");
Check(!Dodge.PauseController(false,false,false,false),"allow walking outside dodge");
var gate = new CapabilityGate();
var attacks = new CapabilityGate();
Check(attacks.Suppress(0b1011,0b1110)==1,"lock attacks and preserve movement capabilities");
Check(attacks.Release(0b10000,0b1110)==0b11010,"only restore previous capabilities");
Check(attacks.Release(0,0b1110)==0,"release is idempotent");
var buffer = new FollowUp();
buffer.Press(1); buffer.Press(2);
Check(buffer.Take(true,false,false)==1,"first attack queued");
Check(buffer.Take(true,false,false)==0,"consume only once");
buffer.Press(1);
Check(buffer.Take(false,false,false)==0 && buffer.Take(true,false,false)==0,"cancel on interruption");
buffer.Press(1);
Check(buffer.Take(true,true,false)==0,"held attack left to engine");
buffer.Press(1);
Check(buffer.Take(true,false,true)==0,"guard cancels tap");
Check(Dodge.Carry(.1f,4,0,.35f)==.35f,"running takeoff");
Check(Dodge.Carry(.1f,1,0,.14f)==.14f,"walking takeoff");
Check(Dodge.Carry(.1f,0,0,.35f)==0,"stationary");
Check(Dodge.Carry(.25f,5,0,.35f)==0,"late drift");
Check(Dodge.Carry(.1f,9,.6f,.35f)==0,"carry bounded");
Check(Dodge.Carry(.1f,9,0,1)==.60f,"large push capped");
const uint jump = 4, other = 0x80000001;
Check(gate.Suppress(other|jump,jump)==other,"remove jump alone");
Check(gate.Suppress(other,jump)==other,"keep disabled across ticks");
Check(gate.Release(2,jump)==6,"preserve changed flags on restore");
Check(gate.Release(2,jump)==2,"second release has no effect");
Check(gate.Suppress(other,jump)==other && gate.Release(other,jump)==other,"never grant a missing capability");
gate.Suppress(jump,jump);
Check(gate.Suppress(jump|other,jump)==other,"suppress engine re-enable");
Check(gate.Release(0,jump)==jump,"release before player handover");
Check(gate.Suppress(0,jump)==0 && gate.Release(0,jump)==0,"new player has independent flags");
Check(Dodge.Range(true)==3.2f && Dodge.Range(false)==1.6f,"double agile range");
Check(Dodge.Duration==.8f && Dodge.Phase(-1)==0 && Dodge.Phase(1)==1,"bounded playback");
Check(Dodge.Phase(.2f)==.5f && Dodge.Phase(.4f)==.75f,"early evasion");
foreach (bool agile in new[]{false,true})
foreach (bool side in new[]{false,true})
{
    float range=Dodge.Range(agile);
    float early=Dodge.Progress(.2f,range,false,side);
    float middle=Dodge.Progress(.4f,range,false,side);
    Check(early>range*.50f && early<range*.55f && middle>range*.9f && middle<range,"quick launch");
    Check(Dodge.Progress(.6f,range,false,side)<range,"still settling at .6 s");
    foreach (int hz in new[]{15, 30, 60, 90, 144, 240})
    {
        float prev=0, played=0;
        for (int i=0; i<hz && (float)i/hz<Dodge.Duration; i++)
        {
            float now=(float)i/hz, dt=Math.Min(1f/hz,Dodge.Duration-now);
            float cur=Dodge.Progress(now+dt,range,false,side);
            if (cur < prev || cur > range) throw new Exception("invalid displacement");
            prev=cur;
            played+=dt*Dodge.PlaybackRate(now,dt,played);
            if (Math.Abs(played-Dodge.Phase(now+dt))>.002f) throw new Exception("native playback drift");
        }
        Check(Math.Abs(prev-range)<.0001 && Math.Abs(played-1)<.002f,$"frame rate {hz}");
    }
}
Check(Dodge.CanStart(false,1f),"ready");
Check(!Dodge.CanStart(true,2),"overlap");
Check(!Dodge.CanStart(false,.99f),"repeat");
Check(Dodge.Landing(d=>d<=.47f,3.2f)==.46f,"minimum landing");
Check(Dodge.Landing(d=>false)==0,"no landing");
Check(Dodge.Landing(d=>d>.9f)==Dodge.Range(true),"cross obstacle");
Check(Math.Abs(Dodge.Landing(d=>d<.75f)-.70f)<.001f,"shorten");
Check(Dodge.Landing(d=>d<.45f)==0,"too short");
Check(Dodge.Progress(.19f,1,true)==0 && Dodge.Progress(.2f,1,true)==1,"cross once at midpoint");
Check(Dodge.Progress(.8f,.76f,false)==.76f,"scaled travel");
for (int mask=0; mask<16; mask++)
{
    bool w=(mask&1)!=0, a=(mask&2)!=0, s=(mask&4)!=0, d=(mask&8)!=0;
    string action=Dodge.Direction(w,a,s,d,out float x,out float y);
    int horizontal = d==a ? 0 : d ? 1 : -1;
    int vertical = w==s ? (horizontal==0 ? -1 : 0) : w ? 1 : -1;
    bool side=horizontal!=0 && vertical==0;
    foreach (bool agile in new[]{false,true})
        Check(Dodge.IsSide(x,y)==side && Dodge.Progress(.8f,Dodge.Range(agile),false,side)==(agile ? 3.2f : 1.6f),$"landing {mask}");
    Check(Math.Abs(x*x+y*y-1)<.0001 && Math.Sign(x)==horizontal && Math.Sign(y)==vertical &&
          action==(horizontal>0 ? Tuning.Right : horizontal<0 ? Tuning.Left : vertical>0 ? Tuning.Forward : Tuning.Back),$"WASD {mask}");
}
Check(!Dodge.SafeHeight(-.2f) && !Dodge.SafeHeight(.2f) && Dodge.SafeHeight(.03f),"height");
Check(Dodge.OnPath(.4f,0) && !Dodge.OnPath(.4f,.3f) && !Dodge.OnPath(3.5f,0),"drift");
Check(Dodge.AcceptClip(true,.01f,0) && !Dodge.AcceptClip(false,.1f,1),"interruption");
Check(Dodge.AcceptClip(false,.79f,8) && !Dodge.AcceptClip(false,.79f,0),"blend");
Check(Math.Abs(Dodge.Landing(d=>d<=1.65f,3.2f)-1.6f)<.001f,"agile short landing");
Check(Dodge.OnPath(1.58f,0,1.6f) && !Dodge.OnPath(1.9f,0,1.6f),"base range");
Check(Dodge.Progress(.21f,3.2f,true,true)==3.2f && Dodge.Progress(.19f,3.2f,true,true)==0,"side crossing");
Check(Math.Abs(Pose.Wide.Hips[9].Z+.3f)<.001f,"Blender mid-dodge depth");
var basis=Quaternion.CreateFromYawPitchRoll(.55f,-.3f,.7f);
var parent=Quaternion.CreateFromYawPitchRoll(.71f,.01f,-1);
var ancestor=Quaternion.CreateFromYawPitchRoll(-.12f,.3f,.29f);
var local=Quaternion.CreateFromYawPitchRoll(.18f,-.34f,.45f);
foreach (bool left in new[]{false,true})
for(int f=0; f<Pose.Frames; f++)
{
    Pose.Sample(f*.8f/(Pose.Frames-1),out int frame,out float part,out float blend);
    Check(Math.Abs(frame+part-f)<.001f && blend>=0 && blend<=1 &&
          (f!=0 && f!=18 || blend==0),"pose sampling");
    for(int i=0;i<Pose.Bones;i++)
    {
        Vector3 axis=Vector3.Normalize(new Vector3(.01f,.05f,-.7f));
        var delta=Pose.Wide.ModelTurn(f,i,basis,axis,left);
        var solved=Pose.Local(delta,ancestor,parent,local);
        var actual=ancestor*parent*solved;
        Check(Math.Abs(Quaternion.Dot(actual,delta*parent*local))>.9999f,"hierarchy cancellation");
        if (Pose.Limb(i))
        {
            int j=left ? new[]{0,1,2,6,7,8,3,4,5,12,13,14,9,10,11}[i] : i;
            Vector3 target=Pose.Wide.Axis[f,j];
            if (left) target.X=-target.X;
            Check(Vector3.Distance(Vector3.Transform(axis,delta),Vector3.Transform(target,basis))<.001f,"limb retarget");
        }
    }
}
Console.WriteLine($"{count} offline checks passed.");
