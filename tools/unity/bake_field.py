# 잠실 구장 바닥 텍스처 굽기: sim.js surface() 경계 그대로 (잔디/내야 흙/마운드/워닝트랙) + 잔디 깎은 무늬 + 석회 라인
import numpy as np, math
from PIL import Image, ImageFilter
import sys,os
S=os.path.join(os.path.dirname(__file__),'../../unity/Assets/HomerunKing/Art/Stadium/')
def tex(n): return np.asarray(Image.open(S+n).convert('RGB')).astype(np.float32)/255
G,D,M,T,C = tex('grass.jpg'), tex('dirt_infield.jpg'), tex('mound.jpg'), tex('warning_track.jpg'), tex('concrete.jpg')
BASE=27.43; H=BASE/math.sqrt(2); FOUL=math.pi/4; MOUND=(0,18.44)
def fenceR(phi):
    a=np.minimum(np.abs(phi),FOUL); return 100+25*np.power(np.maximum(0,np.cos(2*a)),0.644)
def standR(phi):
    a=np.abs(phi); r=np.where(a<=FOUL,fenceR(phi),0.0)
    r=np.where(a>3*math.pi/4,18+4*(math.pi-a)/(math.pi/4),r)
    mid=(a>FOUL)&(a<=3*math.pi/4)
    with np.errstate(divide='ignore'): v=np.maximum(18,np.minimum(100,22/np.sin(np.maximum(a-FOUL,1e-6))))
    return np.where(mid,v,r)
def classify(x,z):  # sim 좌표
    r=np.hypot(x,z); phi=np.arctan2(x,z); a=np.abs(phi)
    out=np.zeros(x.shape,np.uint8)  # 0 grass 1 dirt 2 mound 3 track 4 outside(콘크리트)
    fair=a<=FOUL
    outside = np.where(fair, r>fenceR(phi), r>standR(phi))
    track = np.where(fair, r>fenceR(phi)-4.5, r>standR(phi)-2.8) & ~outside
    dirt = (r<3.96) | (np.hypot(x-MOUND[0],z-MOUND[1])<2.74)
    for bx,bz in [(-H,H),(0,2*H),(H,H)]: dirt|=np.hypot(x-bx,z-bz)<3.0
    for bx,bz in [(-H,H),(H,H)]:
        t=np.clip((x*bx+z*bz)/(BASE*BASE),0,1); dirt|=np.hypot(x-bx*t,z-bz*t)<0.85
    k=0.86*H; ig=(np.abs(x)/k+np.abs(z-H)/k)<=1
    arc=(np.hypot(x-MOUND[0],z-MOUND[1])<28.96)&(z+2.55>=np.abs(x))
    out[(arc)&~ig]=1; out[dirt]=1
    out[np.hypot(x-MOUND[0],z-MOUND[1])<2.74]=2
    out[track]=3; out[outside]=4
    return out
def sample(T,ux,uz,tile):
    h,w,_=T.shape; i=((uz/tile)%1*h).astype(int)%h; j=((ux/tile)%1*w).astype(int)%w; return T[i,j]
def bake(x0,x1,z0,z1,N,stripe,name):
    us=np.linspace(x0,x1,N,endpoint=False)+(x1-x0)/N/2; vs=np.linspace(z1,z0,N,endpoint=False)-(z1-z0)/N/2  # 이미지 위 = +z
    UX,UZ=np.meshgrid(us,vs); SX=-UX  # Unity x = -sim x
    cl=classify(SX,UZ)
    def soft(m,rad): return np.asarray(Image.fromarray((m*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(rad))).astype(np.float32)[...,None]/255
    px=(x1-x0)/N; rad=max(0.6,0.05/px)
    g=sample(G,UX,UZ,5.0); d=sample(D,UX,UZ,3.2)*np.array([0.9,0.86,0.84],np.float32); m=sample(M,UX,UZ,3.2); t=sample(T,UX,UZ,4.0); c=sample(C,UX,UZ,4.0)
    # 잔디 깎은 무늬: 대각 체크(외야 6m, 내야 3m) + 아주 옅은 결
    c45=math.cos(math.pi/4); a=np.floor((UX*c45+UZ*c45)/stripe); b=np.floor((-UX*c45+UZ*c45)/stripe)
    chk=((a+b)%2)[...,None]; band=(np.floor(UZ/ (stripe*1.4))%2)[...,None]; g=g*np.where(chk>0,1.035,0.965)*np.where(band>0,1.015,0.985)
    g=g*np.array([0.80,0.88,0.72],np.float32)  # 잔디 채도 살짝 차분하게
    col=g.copy()
    for kk,tx in [(1,d),(2,m),(3,t),(4,c)]:
        w=soft((cl==kk).astype(np.float32),rad); col=col*(1-w)+tx*w
    # 잔디-흙 경계 '립': 경계 안쪽 흙을 살짝 어둡게
    gm=soft((cl==0).astype(np.float32),rad*4); edge=np.clip(gm*(1-gm)*4,0,1)*((cl==1)[...,None])
    col=col*(1-0.18*edge)
    # 석회 라인
    lw=0.038; r=np.hypot(UX,UZ); phi=np.arctan2(UX,UZ)
    line=(np.abs(np.abs(UX)-UZ)/math.sqrt(2)<lw)&(UZ>0.6)&(r<fenceR(phi))
    def rect(xa,xb,za,zb):  # 외곽선
        inx=(UX>=xa-lw)&(UX<=xb+lw); inz=(UZ>=za-lw)&(UZ<=zb+lw)
        return inx&inz&~((UX>xa+lw)&(UX<xb-lw)&(UZ>za+lw)&(UZ<zb-lw))
    for s in (1,-1):
        xa,xb=sorted([s*0.366,s*1.586]); line|=rect(xa,xb,-0.715,1.115)          # 타자석
    line|=rect(-0.545,0.545,-3.155,-0.715)&(UZ<-0.715+lw)|((np.abs(np.abs(UX)-0.545)<lw)&(UZ<-0.715)&(UZ>-3.155))  # 포수석
    line|=(np.abs(np.hypot(UX-0,UZ-0)-3.96)<lw*0.6)&False
    lm=soft(line.astype(np.float32),max(0.5,rad*0.6))
    col=col*(1-lm*0.92)+np.array([0.95,0.95,0.93],np.float32)*lm*0.92
    Image.fromarray((np.clip(col,0,1)*255).astype(np.uint8)).save(S+f'{name}.jpg',quality=90)
    print(name,N,f'{px*100:.1f}cm/px')
bake(-130,130,-25,235,4096,8.0,'field_full')
bake(-32,32,-8,56,4096,8.0,'field_infield')
