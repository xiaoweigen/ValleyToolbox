
from pathlib import Path
import wave, math, random, sys, array
P=Path(sys.argv[1]); R=24000; tau=math.tau
def render(name, dur, fn, peak=.63, loop=False):
    rng=random.Random(17431+sum(map(ord,name))); n=round(dur*R); lo=0; hi=0; samples=[]
    for i in range(n):
        t=i/R
        w=rng.uniform(-1,1); lo+=.034*(w-lo); hi+=.16*(w-hi)
        edge=1 if loop else min(1,t/.012,(dur-t)/.035)
        samples.append(fn(t,t/dur,lo,hi)*edge)
    m=max(abs(x) for x in samples)
    out=array.array('h',(round(32767*peak*x/m) for x in samples))
    with wave.open(str(P/(name+'.wav')),'wb') as f:
        f.setparams((1,2,R,n,'NONE','not compressed')); f.writeframes(out.tobytes())
    print(name,n,round(peak*32767))
def s(f,t): return math.sin(tau*f*t)
def chirp(t,f,k): return s(f+k*t/2,t)
def impact(t,l,h,f,k,decay): return (chirp(t,f,k)+.25*chirp(t,2.25*f,k*1.8)+.65*h+.65*l)*math.exp(-t*decay)
# Classic: rounded space fracture, rotation and bright closure.
render('vt-classic-open',.60,lambda t,u,l,h:impact(t,l,h,118,-130,6)+.28*s(375,t)*math.exp(-t*17),.66)
render('vt-classic-pull',2,lambda t,u,l,h:(.72*s(59,t)+.28*s(118,t)+.13*s(241,t))*(.65+.35*s(2.0,t)),.39,True)
render('vt-classic-end',.62,lambda t,u,l,h:(chirp(t,202,340)+.35*chirp(t,379,510))*(1-u)**3+.25*impact(t,l,h,105,-60,6),.58)
# Gravity: no glass attack; a low, slowly beating pressure.
render('vt-gravity-open',.93,lambda t,u,l,h:(chirp(t,105,-46)+.55*s(74,t)+.45*l)*math.sin(math.pi*u)**1.7,.61)
render('vt-gravity-pull',2,lambda t,u,l,h:s(47,t)+.65*s(49,t)+.25*s(96,t)+.10*s(132,t),.43,True)
render('vt-gravity-end',.73,lambda t,u,l,h:(chirp(t,88,-53)+.44*chirp(t,154,-88)+.25*l)*(1-u)**2,.53)
# Void: hollow opening, receding atmosphere, full return impact.
render('vt-void-open',.78,lambda t,u,l,h:.63*impact(t,l,h,154,-114,4.1)+.73*l*math.sin(math.pi*u),.64)
render('vt-void-pull',2,lambda t,u,l,h:(.65*s(57,t)+.36*s(87,t)+.2*s(173,t))*(.7+.3*s(1.5,t)),.37,True)
render('vt-void-end',.79,lambda t,u,l,h:.96*impact(t,l,h,107,-76,3.9)+.36*chirp(t,210,75)*(1-u)**3,.76)
# Whale: soft splash, rounded intake, designed nonspeech animal-vocal formants.
render('vt-whale-land',.45,lambda t,u,l,h:.85*impact(t,l,h,105,-125,10)+.18*chirp(t,450,-700)*math.exp(-t*15),.55)
render('vt-whale-pull',2,lambda t,u,l,h:(.78*s(77,t)+.38*s(153,t)+.16*s(227,t))*(.66+.19*s(2,t)+.09*s(3.5,t)),.32,True)
def vocal(t,d,empty):
    u=t/d
    phase=t*(335-65*u+115*u*u) if empty else t*(391-71*u+6*u*u)
    wob=.044*s(6.6,t)+.016*s(13,t)
    if empty:
        shape=(1,.51,.23,.08,.066,.023)
        env=math.sin(math.pi*u)**1.12*(.77+.23*u)
    else:
        shape=(1,.57,.25,.18,.06,.024)
        env=math.sin(math.pi*u)**1.32*(.78+.22*math.exp(-((u-.46)/.17)**2))
    y=sum(a*math.sin(tau*i*phase+wob*i+.25*i) for i,a in enumerate(shape,1))
    if not empty:
        g=math.exp(-((u-.25)/.083)**2)
        y+=.24*g*chirp(t,510,-420)
    return y*env
render('vt-whale-got',.43,lambda t,u,l,h:vocal(t,.43,False),.58)
render('vt-whale-empty',.52,lambda t,u,l,h:vocal(t,.52,True),.56)
# Short versions: two split accents vs. immediate earthy detonation.
render('vt-fold-split',.63,lambda t,u,l,h:impact(t,l,h,164,-190,7)+.47*chirp(t,485,-410)*math.exp(-t*11),.67)
render('vt-fold-return',.51,lambda t,u,l,h:(chirp(t,263,-194)+.34*chirp(t,404,-300))*(1-u)**3,.51)
render('vt-direct-hit',.36,lambda t,u,l,h:impact(t,l,h,119,-175,11)+.27*chirp(t,333,-510)*math.exp(-t*15),.66)
render('vt-direct-pull',.24,lambda t,u,l,h:(chirp(t,280,-640)+.24*chirp(t,487,-930))*(1-u)**2,.39)