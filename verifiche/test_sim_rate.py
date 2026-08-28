"""E6 bis — modello avversariale: virate continue, accelerazioni, timestamp
arrotondati al secondo, compressione parziale (solo in crociera)."""
import math, random, statistics as st
random.seed(4242)
R = 3440.065
def gc(a,b):
    (p,l),(q,m)=map(math.radians,a),map(math.radians,b)
    h=math.sin((q-p)/2)**2+math.cos(p)*math.cos(q)*math.sin((m-l)/2)**2
    return 2*R*math.asin(min(1,math.sqrt(h)))
def mv(la,lo,h,nm):
    d,t=nm/R,math.radians(h); a=math.radians(la); b=math.radians(lo)
    a2=math.asin(math.sin(a)*math.cos(d)+math.cos(a)*math.sin(d)*math.cos(t))
    b2=b+math.atan2(math.sin(t)*math.sin(d)*math.cos(a),math.cos(d)-math.sin(a)*math.sin(a2))
    return math.degrees(a2),math.degrees(b2)

def volo(minuti=90, rate_fn=lambda t:1.0, dt_med=10.1, jitter=2.5,
         turn_frac=0.25, accel=True, round_ts=True):
    """Integrazione a passo fine (1 s) con virate continue e accelerazioni;
    il tracker campiona ogni ~dt_med secondi."""
    la,lo,hdg,gs = 45.0,9.0,90.0,160.0
    t=0.0; fine=minuti*60; nxt=dt_med; pts=[]
    turn_rate=0.0; turn_left=0
    while t<fine:
        # profilo di velocità: salita 0-12', crociera, discesa ultimi 15'
        if accel:
            tgt = 160+ (450-160)*min(1,t/720) if t<720 else (450 if t<fine-900 else 450-(450-150)*min(1,(t-(fine-900))/900))
            gs += max(-1.2,min(1.2,(tgt-gs)*0.02))
        if turn_left<=0 and random.random()<turn_frac/60:
            turn_rate=random.choice([-3,-2,-1.5,1.5,2,3]); turn_left=random.randint(10,40)
        if turn_left>0: hdg=(hdg+turn_rate)%360; turn_left-=1
        r=rate_fn(t)
        la,lo=mv(la,lo,hdg, gs*r/3600)          # 1 secondo reale
        t+=1
        if t>=nxt:
            ts = round(t) if round_ts else t
            pts.append((ts, round(la,4), round(lo,4), gs*random.uniform(0.995,1.005)))
            nxt = t + max(2.0, random.gauss(dt_med,jitter))
    return pts

def rr(pts):
    o=[]
    for (t0,a0,b0,g0),(t1,a1,b1,g1) in zip(pts,pts[1:]):
        dt=t1-t0
        if dt<=0: continue
        gp=gc((a0,b0),(a1,b1))/(dt/3600); gr=(g0+g1)/2
        if gr>60: o.append(gp/gr)
    return o

def show(nome,pts):
    r=sorted(rr(pts)); p=lambda q:r[int(q*(len(r)-1))]
    print(f"{nome:38} n={len(r):4} mediana={st.median(r):5.3f} p01={p(.01):5.3f} "
          f"p99={p(.99):5.3f} min={min(r):5.3f} max={max(r):5.3f}")
    return r

print("=== Modello avversariale (virate continue, accelerazioni, ts al secondo) ===\n")
a=show("1x  medio raggio",            volo())
b=show("1x  molte virate (VFR/circuiti)", volo(turn_frac=0.9, dt_med=10.1))
c=show("1x  campionamento 12.9 s",     volo(dt_med=12.9,jitter=4))
d=show("1x  volo corto 25 min",        volo(minuti=25,turn_frac=0.6))
uno = a+b+c+d
print()
e=show("2x  intero volo",              volo(rate_fn=lambda t:2.0))
f=show("2x  solo in crociera",         volo(rate_fn=lambda t: 2.0 if 900<t<4200 else 1.0))
g=show("4x  intero volo",              volo(rate_fn=lambda t:4.0))
print()
print(f"1x  (tutti i profili): max = {max(uno):.3f}   campioni = {len(uno)}")
print(f"2x  (intero volo):     min = {min(e):.3f}")
for s in (1.15,1.25,1.35,1.5):
    fp=sum(1 for v in uno if v>s)
    fn=sum(1 for v in e if v<=s)
    # regola robusta: mediana su finestra scorrevole di 30 campioni
    def fin(r,w=30): return [st.median(r[i:i+w]) for i in range(0,max(1,len(r)-w))]
    fp_w=sum(1 for v in fin(uno) if v>s); fn_w=sum(1 for v in fin(e) if v<=s)
    fp_p=sum(1 for v in fin(rr(volo(rate_fn=lambda t: 2.0 if 900<t<4200 else 1.0))) if v>s)
    print(f"soglia {s:4.2f} | per-campione: FP {fp:3}/{len(uno)}  FN {fn:3}/{len(e)}"
          f" | mediana-30: FP {fp_w:3}  FN {fn_w:3} | finestre >soglia su 2x-parziale: {fp_p}")
