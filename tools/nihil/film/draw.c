// Nihil Force demo renderer: ray-traced courtyard + capsule bodies + floor holes, then 3D smoke/fire particles splatted with depth.
// draw scene.bin W H > raw rgb24
#include <stdio.h>
#include <stdlib.h>
#include <math.h>
#include <string.h>
typedef struct{float x,y,z;}V;static inline V v(float x,float y,float z){return (V){x,y,z};}
static inline V add(V a,V b){return v(a.x+b.x,a.y+b.y,a.z+b.z);}static inline V sub(V a,V b){return v(a.x-b.x,a.y-b.y,a.z-b.z);}static inline V mul(V a,float k){return v(a.x*k,a.y*k,a.z*k);}static inline float dot(V a,V b){return a.x*b.x+a.y*b.y+a.z*b.z;}static inline V nrm(V a){return mul(a,1/sqrtf(dot(a,a)+1e-12f));}
static inline float cl(float x){return x<0?0:x>1?1:x;}static inline float mixf(float a,float b,float k){return a+(b-a)*k;}static inline V mix(V a,V b,float k){return add(mul(a,1-k),mul(b,k));}
static inline float sm(float a,float b,float x){float t=cl((x-a)/(b-a));return t*t*(3-2*t);}
typedef struct{V a,b;float r;int m;float dark;V c;float br;}Cap;static Cap caps[600];static int nc;
typedef struct{float x,z,r,k;}Hole;static Hole holes[8];static int nh;
typedef struct{V p,s;float size,a,r,g,b;int add;float seed;float z,sx,sy,tx,ty,rp;}P;static P*ps;static int np,capP;
static float hash(int x,int y){unsigned h=x*374761393u+y*668265263u;h=(h^(h>>13))*1274126177u;return ((h^(h>>16))&0xffff)/65535.f;}
static float noise(float x,float y){int i=floorf(x),j=floorf(y);float a=x-i,b=y-j;a=a*a*(3-2*a);b=b*b*(3-2*b);return mixf(mixf(hash(i,j),hash(i+1,j),a),mixf(hash(i,j+1),hash(i+1,j+1),a),b);}
static float fbm(float x,float y){return noise(x,y)*.5f+noise(x*2.1f,y*2.1f)*.3f+noise(x*4.7f,y*4.7f)*.2f;}
static float cap(V o,V d,const Cap*c){V ba=sub(c->b,c->a),oa=sub(o,c->a);float bb=dot(ba,ba),bd=dot(ba,d),bo=dot(ba,oa),rd=dot(d,oa),oo=dot(oa,oa),A=bb-bd*bd,B=bb*rd-bo*bd,C=bb*oo-bo*bo-c->r*c->r*bb,h=B*B-A*C;if(h>=0&&A>1e-9f){float t=(-B-sqrtf(h))/A,y=bo+t*bd;if(y>0&&y<bb)return t;V oc=y<=0?oa:sub(o,c->b);B=dot(d,oc);C=dot(oc,oc)-c->r*c->r;h=B*B-C;if(h>0)return -B-sqrtf(h);}else if(bb<1e-9f){B=dot(d,oa);C=oo-c->r*c->r;h=B*B-C;if(h>0)return -B-sqrtf(h);}return -1;}
static float box(V o,V d,V lo,V hi,V*n){float t0=-1e9f,t1=1e9f;int ax=0;float*O=&o.x,*D=&d.x,*L=&lo.x,*H=&hi.x;for(int i=0;i<3;i++){float iv=1/(fabsf(D[i])<1e-7f?1e-7f:D[i]),a=(L[i]-O[i])*iv,b=(H[i]-O[i])*iv;if(a>b){float q=a;a=b;b=q;}if(a>t0){t0=a;ax=i;}if(b<t1)t1=b;}if(t1<t0||t0<0)return -1;*n=v(0,0,0);(&n->x)[ax]=D[ax]>0?-1:1;return t0;}
static V SUN;static float T;
static float inHole(float x,float z){float best=0;for(int i=0;i<nh;i++){float dx=x-holes[i].x,dz=z-holes[i].z,d=sqrtf(dx*dx+dz*dz),r=holes[i].r;float wob=1+.08f*sinf(atan2f(dz,dx)*5+T*2+i)+.05f*sinf(atan2f(dz,dx)*11-T*3);float k=1-sm(r*wob*.92f,r*wob,d);if(k*holes[i].k>best)best=k*holes[i].k;}return best;}
static int shadow(V p){for(int i=0;i<nc;i++){V oc=sub(p,caps[i].c);float b=dot(oc,SUN),c=dot(oc,oc)-caps[i].br*caps[i].br;if(b*b-c<0||(c>0&&b>0))continue;if(cap(p,SUN,&caps[i])>.01f)return 1;}return 0;}
static V sky(V d){float t=cl(d.y*1.4f);V c=mix(v(.46f,.40f,.40f),v(.13f,.15f,.22f),sqrtf(t));float s=powf(cl(dot(d,SUN)),60);c=add(c,mul(v(1.2f,.7f,.45f),s*.5f));c=add(c,mul(v(.10f,.09f,.10f),fbm(d.x*3+5,d.y*7+d.z)*cl(1-d.y*2)));return c;}
static float tx[6]={-5.2f,5.2f,-5.2f,5.2f,-5.2f,5.2f},tz[6]={6,6,13,13,20,20};
static const V mc[16]={{0,0,0},{.20f,.17f,.15f},{.48f,.33f,.25f},{.11f,.10f,.10f},{.45f,.43f,.42f},{.30f,.22f,.12f},{.30f,.29f,.28f},{.05f,.05f,.06f},{.50f,.34f,.26f},{.014f,.013f,.016f},{.32f,.10f,.08f},{.12f,.18f,.30f},{.30f,.26f,.14f},{.20f,.22f,.14f},{.7f,.7f,.72f},{.12f,.09f,.07f}};
static V trace(V o,V d,float*T_,int depth){float t=1e9f;V n={0,1,0},alb={0,0,0};int m=-1;
 if(d.y<-1e-5f){float q=-o.y/d.y;if(q>0){V p=add(o,mul(d,q));if(inHole(p.x,p.z)<.98f){t=q;m=0;}}}
 V bn;float q;
 #define BOX(lo,hi,id) q=box(o,d,lo,hi,&bn);if(q>0&&q<t){t=q;n=bn;m=id;}
 BOX(((V){-14,0,24}),((V){14,7,26}),10) BOX(((V){-12,0,-12}),((V){-10,5,26}),10) BOX(((V){10,0,-12}),((V){12,5,26}),10)
 for(int i=0;i<6;i++){float s=tx[i]<0?-1:1,x=tx[i]+s*1.6f,z=tz[i];BOX(((V){x-.45f,0,z-.45f}),((V){x+.45f,4.6f,z+.45f}),11) BOX(((V){x-.62f,0,z-.62f}),((V){x+.62f,.35f,z+.62f}),11) BOX(((V){x-.62f,4.3f,z-.62f}),((V){x+.62f,4.75f,z+.62f}),11)}
 int hit=-1;for(int i=0;i<nc;i++){V oc=sub(o,caps[i].c);float b=dot(oc,d),c=dot(oc,oc)-caps[i].br*caps[i].br;if(b*b-c<0||(c>0&&b>0))continue;q=cap(o,d,&caps[i]);if(q>.02f&&q<t){t=q;hit=i;}}
 // below the floor inside a hole: nothing but dark
 float below=0;
 if(hit>=0){V p=add(o,mul(d,t));if(p.y<0)below=-p.y;}
 if(m<0&&hit<0){if(d.y<0){float q2=-o.y/d.y;*T_=q2;return v(0,0,0);} *T_=1e9f;return sky(d);}
 V p=add(o,mul(d,t));float dk=0;
 if(hit>=0){Cap*c=&caps[hit];V ba=sub(c->b,c->a);float h=cl(dot(sub(p,c->a),ba)/(dot(ba,ba)+1e-9f));n=nrm(sub(p,add(c->a,mul(ba,h))));
  alb=mc[c->m&15];if(c->m==1||c->m>=10)alb=mul(alb,.8f+.45f*noise(p.x*30+hit,p.y*30));dk=c->dark;
  if(c->m==5){*T_=t;return alb;}m=100;}
 else if(m==0){float ts=1.2f,gx=p.x/ts,gz=p.z/ts;int row=floorf(gz);gx+=row&1?.5f:0;int col=floorf(gx);float fx=gx-col,fz=gz-row,e=fminf(fminf(fx,1-fx),fminf(fz,1-fz))*ts;float g=.26f+.10f*hash(col,row)+.08f*(fbm(p.x*3,p.z*3)-.5f);g*=mixf(.45f,1,cl(e/.03f));alb=v(g,g*.95f,g*.9f);n=nrm(v((noise(p.x*6,p.z*6)-.5f)*.12f,1,(noise(p.x*6+9,p.z*6)-.5f)*.12f));
  float hk=inHole(p.x,p.z);if(hk>0){alb=mul(alb,1-hk);} 
  // scorch round holes
  for(int i=0;i<nh;i++){float dx=p.x-holes[i].x,dz=p.z-holes[i].z,dd=sqrtf(dx*dx+dz*dz)-holes[i].r;if(dd>0&&dd<1.4f)alb=mul(alb,1-.55f*holes[i].k*(1-dd/1.4f)*(.6f+.4f*fbm(p.x*2,p.z*2)));}}
 else{float u=fabsf(n.x)>.5f?p.z:p.x,y=p.y;float bh=m==10?.55f:.7f,bw=m==10?1.15f:.9f;int row=floorf(y/bh);float gx=u/bw+(row&1?.5f:0);int col=floorf(gx);float fx=gx-col,fy=y/bh-row,e=fminf(fminf(fx,1-fx)*bw,fminf(fy,1-fy)*bh);float g=.30f+.09f*hash(col+50,row)+.08f*(fbm(u*2.5f,y*2.5f)-.5f);g*=mixf(.45f,1,cl(e/.03f));alb=v(g,g*.95f,g*.9f);
  if(m==10&&fabsf(n.z)>.5f){float ax=p.x-8*roundf(p.x/8),ay=p.y;int in=fabsf(ax)<1.5f&&(ay<2.6f||(ax*ax+(ay-2.6f)*(ay-2.6f)<2.25f));if(in)alb=mul(alb,.08f);}}
 alb=mix(alb,v(.006f,.006f,.008f),dk);
 float l=dot(n,SUN);V c=mul(v(.20f,.21f,.26f),(.55f+.45f*n.y));if(l>0&&!shadow(add(p,mul(n,.01f))))c=add(c,mul(v(1.55f,1.25f,1.0f),l));
 for(int i=0;i<6;i++){V L=sub(v(tx[i]+(tx[i]<0?-1:1)*.95f,2.3f,tz[i]),p);float dd=dot(L,L);float k=dot(n,L)/sqrtf(dd);if(k>0)c=add(c,mul(v(3.0f,1.4f,.5f),k*1.2f/(dd+.6f)));}
 c=v(c.x*alb.x,c.y*alb.y,c.z*alb.z);if(hit>=0){float rim=powf(1-cl(-dot(n,d)),3);c=add(c,mul(v(.16f,.15f,.16f),rim*.6f*(1-dk*.8f)));}
 c=mix(mul(sky(nrm(v(d.x,.02f,d.z))),1-dk*.9f-(below>0?.9f:0)),c,expf(-t*.018f));
 if(below>0)c=mul(c,expf(-below*2.6f));
 for(int i=0;i<6;i++){V f=v(tx[i]+(tx[i]<0?-1:1)*.95f,2.3f,tz[i]);float s=dot(sub(f,o),d);if(s>0&&s<t+.4f){V e=sub(add(o,mul(d,s)),f);float r2=e.x*e.x+e.z*e.z+e.y*e.y*.35f;c=add(c,mul(v(3,1.3f,.35f),.9f*expf(-r2*90)+.03f*expf(-r2*4)));}}
 *T_=t;return c;}
static int W,H;static float*img,*dep;
static int cmpz(const void*a,const void*b){float x=((P*)a)->z,y=((P*)b)->z;return x<y?1:x>y?-1:0;}
static void splat(V cp,V R,V U,V F,float th,float asp){
 for(int i=0;i<np;i++){P*p=ps+i;V l=sub(p->p,cp);p->z=dot(l,F);if(p->z<.06f){p->z=-1;continue;}p->sx=(dot(l,R)/(p->z*th*asp)*.5f+.5f)*W;p->sy=(.5f-dot(l,U)/(p->z*th)*.5f)*H;p->rp=p->size/(p->z*th)*.5f*H;
  V e=add(p->p,p->s),le=sub(e,cp);float ze=fmaxf(.06f,dot(le,F));p->tx=(dot(le,R)/(ze*th*asp)*.5f+.5f)*W-p->sx;p->ty=(.5f-dot(le,U)/(ze*th)*.5f)*H-p->sy;}
 qsort(ps,np,sizeof(P),cmpz);
 #pragma omp parallel for schedule(static)
 for(int band=0;band<16;band++){int by0=band*H/16,by1=(band+1)*H/16;
 for(int i=0;i<np;i++){P*p=ps+i;if(p->z<0||p->rp<.3f)continue;float rp=p->rp,ax=p->tx,ay=p->ty,al=ax*ax+ay*ay;float ext=sqrtf(al);
  int x0=fmaxf(0,p->sx-rp*1.6f-fmaxf(0,-ax)-1),x1=fminf(W-1,p->sx+rp*1.6f+fmaxf(0,ax)+1),y0=fmaxf(by0,p->sy-rp*1.6f-fmaxf(0,-ay)-1),y1=fminf(by1-1,p->sy+rp*1.6f+fmaxf(0,ay)+1);if(x0>x1||y0>y1)continue;
  float r=powf(p->r,2.2f),g=powf(p->g,2.2f),b=powf(p->b,2.2f);
  for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){float qx=x+.5f-p->sx,qy=y+.5f-p->sy,k=0,dd;
   if(ext>.5f){k=(qx*ax+qy*ay)/al;k=k<-.25f?-.25f:k>1?1:k;}float px=qx-ax*k,py=qy-ay*k;float rr=rp*(ext>.5f?(1-.75f*fmaxf(k,0)):1);dd=(px*px+py*py)/(rr*rr+1e-6f);if(dd>2.6f)continue;
   int idx=y*W+x;float sz=dep[idx];if(p->z>sz+.05f)continue;float soft=cl((sz-p->z)/.35f+.15f);
   float f=expf(-dd*1.9f);float nu=(px/(rp+1e-3f))*1.3f+p->seed,nv=(ext>.5f?k*2.2f:qy/(rp+1e-3f)*1.3f)+p->seed*1.7f-T*1.5f;float nz=fbm(nu*1.6f+7,nv*1.6f);f=fminf(1,f*1.35f)*sm(.42f,.62f,nz+.5f-dd*.22f-(ext>.5f?fmaxf(k,0)*.35f:0));
   float a=cl(f*p->a*soft);if(a<.002f)continue;float*o=img+idx*3;
   if(p->add){o[0]+=r*a;o[1]+=g*a;o[2]+=b*a;}else{o[0]=o[0]*(1-a)+r*a;o[1]=o[1]*(1-a)+g*a;o[2]=o[2]*(1-a)+b*a;}}}}}
#define RD(x) if(fread(&x,sizeof x,1,f)!=1)goto done
int main(int n,char**a){FILE*f=fopen(a[1],"rb");W=atoi(a[2]);H=atoi(a[3]);int step=n>4?atoi(a[4]):1;img=malloc(W*H*12);dep=malloc(W*H*4);unsigned char*out=malloc(W*H*3);capP=4096;ps=malloc(capP*sizeof(P));
 for(int fr=0;;fr++){int mg;RD(mg);V cp,R,U,F;float fov;RD(T);RD(cp);RD(R);RD(U);RD(F);RD(fov);RD(SUN);float fade;RD(fade);
  RD(nh);for(int i=0;i<nh;i++)fread(holes+i,16,1,f);
  RD(nc);for(int i=0;i<nc;i++){Cap*c=caps+i;fread(&c->a,12,1,f);fread(&c->b,12,1,f);fread(&c->r,4,1,f);fread(&c->m,4,1,f);fread(&c->dark,4,1,f);c->c=mul(add(c->a,c->b),.5f);V e=sub(c->b,c->a);c->br=sqrtf(dot(e,e))*.5f+c->r;}
  RD(np);if(np>capP){capP=np*2;ps=realloc(ps,capP*sizeof(P));}for(int i=0;i<np;i++){P*p=ps+i;fread(&p->p,12,1,f);fread(&p->s,12,1,f);fread(&p->size,4,1,f);fread(&p->a,4,1,f);fread(&p->r,4,1,f);fread(&p->g,4,1,f);fread(&p->b,4,1,f);fread(&p->add,4,1,f);fread(&p->seed,4,1,f);}
  if(fr%step)continue;SUN=nrm(SUN);
  float th=tanf(fov*.5f*M_PI/180),asp=(float)W/H;
  #pragma omp parallel for schedule(dynamic,4)
  for(int y=0;y<H;y++)for(int x=0;x<W;x++){float u=((x+.5f)/W*2-1)*th*asp,w=(1-(y+.5f)/H*2)*th;V d=nrm(add(F,add(mul(R,u),mul(U,w))));float t;V c=trace(cp,d,&t,0);float*o=img+(y*W+x)*3;o[0]=c.x;o[1]=c.y;o[2]=c.z;dep[y*W+x]=t*dot(d,F);}
  splat(cp,R,U,F,th,asp);
  for(int i=0;i<W*H*3;i++){int px=i/3;float qx=(px%W)/(float)W-.5f,qy=(px/W)/(float)H-.5f;float s=img[i]*(1-.6f*(qx*qx+qy*qy))*fade;s=s/(1+s*.35f)*1.25f;out[i]=(unsigned char)(255*powf(cl(s),1/2.2f)+.5f);}fwrite(out,3,W*H,stdout);fflush(stdout);}
 done:return 0;}
