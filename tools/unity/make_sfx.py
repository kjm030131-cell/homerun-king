# 홈런왕 효과음 합성 (48kHz WAV): 물리 기반 — 나무 배트 공명 모드, 가죽 미트, 흙/잔디 바운드, 펜스, 관중
import numpy as np, wave, os
SR=48000; rng=np.random.default_rng(7)
OUT=os.environ.get('OUT',os.path.join(os.path.dirname(__file__),'../../unity/Assets/HomerunKing/Art/SFX'))
def save(name,x,peak=0.9):
    x=x/ (np.max(np.abs(x))+1e-9)*peak
    if x.ndim==1: x=np.stack([x,x],1)
    d=(np.clip(x,-1,1)*32767).astype(np.int16)
    with wave.open(f'{OUT}/{name}.wav','wb') as w: w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes(d.tobytes())
def t(d): return np.arange(int(SR*d))/SR
def env(tt,a,dcy): return (1-np.exp(-tt/a))*np.exp(-tt/dcy)
try:
    from scipy.signal import lfilter
except Exception: lfilter=None
def bp(x,f,q):  # 2차 대역통과 (biquad)
    w0=2*np.pi*f/SR; al=np.sin(w0)/(2*q); b0,b1,b2=al,0,-al; a0,a1,a2=1+al,-2*np.cos(w0),1-al
    if lfilter is not None: return lfilter([b0/a0,b1/a0,b2/a0],[1,a1/a0,a2/a0],x)
    y=np.zeros_like(x); x1=x2=y1=y2=0.0
    for i in range(len(x)):
        v=(b0*x[i]+b1*x1+b2*x2-a1*y1-a2*y2)/a0; x2,x1=x1,x[i]; y2,y1=y1,v; y[i]=v
    return y
def lp(x,f):
    a=np.exp(-2*np.pi*f/SR)
    if lfilter is not None: return lfilter([1-a],[1,-a],x)
    y=np.zeros_like(x); s=0.0
    for i in range(len(x)): s=(1-a)*x[i]+a*s; y[i]=s
    return y
def reverb(x,mix=0.25,dec=1.2):  # 간단한 다중 지연 잔향 (야구장 개방 공간: 짧은 초기 반사 + 긴 꼬리)
    n=int(SR*dec*1.5); ir=rng.standard_normal(n)*np.exp(-np.arange(n)/SR/ (dec/6.9)); ir=lp(ir,4000); ir[:int(SR*0.012)]=0
    for d,g in [(0.021,0.35),(0.037,0.25),(0.061,0.18)]: ir[int(d*SR)]+=g
    y=np.convolve(x,ir); xx=np.concatenate([x,np.zeros(len(y)-len(x))]); y/= np.max(np.abs(y))+1e-9; xx/=np.max(np.abs(xx))+1e-9
    return xx*(1-mix)+y*mix
# ── 배트 타격: 나무 배트 굽힘 모드(실측 ~170Hz·~550Hz·~1.1k·~1.9k·~2.9k) + 접촉 펄스(0.7ms) ──
def bat(kind):
    tt=t(0.9)
    modes={'perfect':[(560,0.11,1),(1150,0.07,0.8),(1950,0.05,0.65),(2950,0.035,0.45),(4200,0.02,0.3)],
           'good':[(540,0.08,1),(1100,0.05,0.7),(1880,0.035,0.5),(2800,0.02,0.3)],
           'weak':[(170,0.06,1),(420,0.04,0.7),(900,0.02,0.4)]}[kind]
    x=np.zeros_like(tt)
    for f,dc,a in modes: x+=a*np.sin(2*np.pi*f*(1+0.002*rng.standard_normal())*tt+rng.random()*6)*np.exp(-tt/dc)
    click=rng.standard_normal(len(tt))*np.exp(-tt/ (0.0012 if kind!='weak' else 0.003)); click=bp(click,3200 if kind!='weak' else 1200,0.7)
    thump=np.sin(2*np.pi*95*tt)*np.exp(-tt/0.03)*(0.6 if kind=='weak' else 0.35)
    x=x*(0.55 if kind=='weak' else 0.8)+click*(1.4 if kind=='perfect' else 1.0)+thump
    return reverb(x,0.22 if kind!='weak' else 0.12,1.6)
for k in ['perfect','good','weak']: save(f'bat_{k}',bat(k))
# 파울팁/빗맞음: 짧고 둔탁
tt=t(0.4); x=bp(rng.standard_normal(len(tt)),900,1.2)*np.exp(-tt/0.012)+0.4*np.sin(2*np.pi*230*tt)*np.exp(-tt/0.02); save('bat_tip',reverb(x,0.1,0.8))
# ── 미트 '팡': 가죽 막 저역 + 고역 찰싹 ──
def mitt(power):
    tt=t(0.6); body=np.sin(2*np.pi*(180+40*power)*tt*(1-0.15*tt))*np.exp(-tt/0.045)
    slap=bp(rng.standard_normal(len(tt)),2200,0.8)*np.exp(-tt/0.006)
    x=body*0.9+slap*(1.2+0.8*power)
    return reverb(x,0.18,1.0)
save('mitt_pop',mitt(1.0)); save('mitt_soft',mitt(0.3))
# ── 바운드: 흙(모래 섞인 퍽) / 잔디(부드러운 툭) ──
tt=t(0.35)
save('bounce_dirt', reverb(bp(rng.standard_normal(len(tt)),700,0.9)*np.exp(-tt/0.02)+0.5*bp(rng.standard_normal(len(tt)),3500,1.5)*np.exp(-tt/0.035),0.1,0.6),0.7)
save('bounce_grass', reverb(lp(rng.standard_normal(len(tt)),900)*np.exp(-tt/0.018)+0.3*np.sin(2*np.pi*140*tt)*np.exp(-tt/0.02),0.08,0.6),0.6)
# ── 펜스 직격: 패딩 둔탁 + 금속 프레임 울림 ──
tt=t(1.2); x=lp(rng.standard_normal(len(tt)),500)*np.exp(-tt/0.05)*1.2+0.25*sum(np.sin(2*np.pi*f*tt)*np.exp(-tt/d) for f,d in [(310,0.25),(740,0.18),(1310,0.1)])
save('fence_hit',reverb(x,0.3,1.8))
# ── 투구 바람 소리(휙) ──
tt=t(0.5); sweep=bp(rng.standard_normal(len(tt)),1800,0.6)*np.sin(np.pi*np.clip(tt/0.42,0,1))**2; save('whoosh',sweep,0.5)
# ── 관중: 웅성임 루프(20초, 이음매 없음) ──
def crowd(dur, mood=0.0):
    n=int(SR*dur); x=np.zeros(n)
    base=lp(rng.standard_normal(n),700)*0.9+lp(rng.standard_normal(n),2500)*0.25
    x+=base
    # 개별 말소리 덩어리: 포먼트 대역 잡음 버스트 수백 개
    for _ in range(int(dur*14)):
        st=rng.integers(0,n); L=int(SR*rng.uniform(0.15,0.6)); seg=rng.standard_normal(L)
        f=rng.choice([350,520,780,1150,1600]); seg=bp(seg,f*rng.uniform(0.85,1.2),4)*np.hanning(L)*rng.uniform(0.3,1.0)
        e=min(n,st+L); x[st:e]+=seg[:e-st]*1.6
    x*= (1+0.15*np.sin(2*np.pi*0.07*np.arange(n)/SR))
    return x
amb=crowd(21.0); fade=int(SR*1.0); amb[:fade]=amb[:fade]*np.linspace(0,1,fade)+amb[-fade:]*np.linspace(1,0,fade); amb=amb[:-fade]  # 루프 이음
L=lp(amb,9000); R=np.roll(L,int(SR*0.013))*0.95+lp(crowd(20.0),9000)*0.15
save('crowd_loop',np.stack([L,R],1),0.6)
# ── 환호: 3.5초 크레센도 (홈런·안타) ──
tt=t(4.0); n=len(tt); sw=np.clip(tt/0.35,0,1)*np.exp(-np.maximum(tt-1.6,0)/1.4)
ch=crowd(4.0)*0.6+bp(rng.standard_normal(n),1100,0.8)*1.4+bp(rng.standard_normal(n),2600,1.0)*0.8
ch=ch*sw; save('crowd_cheer',reverb(ch,0.3,2.2),0.85)
# 탄식(아웃·삼진 때 짧은 '아—')
tt=t(1.8); sw=np.clip(tt/0.12,0,1)*np.exp(-tt/0.7); x=(bp(rng.standard_normal(len(tt)),420,3)+bp(rng.standard_normal(len(tt)),750,3)*0.6)*sw
save('crowd_groan',reverb(x,0.3,1.6),0.6)
print('done',sorted(os.listdir(OUT)))
