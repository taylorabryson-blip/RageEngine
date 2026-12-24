// z-buffer renderer called from python via ctypes. verts already in camera space (x right, y up, z = forward depth), normals too.
#include <math.h>
#include <stdlib.h>
#include <string.h>
static float cl(float x,float a,float b){return x<a?a:x>b?b:x;}
void draw(int W,int H,float f,float*zb,float*col,int nt,int*T,float*V,float*N,float*U,unsigned char*tex,int tw,int th,float spec,float gloss,int twoside){
 for(int k=0;k<nt;k++){int a=T[k*3],b=T[k*3+1],c=T[k*3+2];float*p[3]={V+a*3,V+b*3,V+c*3};if(p[0][2]<0.02f||p[1][2]<0.02f||p[2][2]<0.02f)continue;
  float x[3],y[3],iz[3];for(int i=0;i<3;i++){iz[i]=1/p[i][2];x[i]=W/2.f+p[i][0]*iz[i]*f;y[i]=H/2.f-p[i][1]*iz[i]*f;}
  int x0=(int)cl(floorf(fminf(x[0],fminf(x[1],x[2]))),0,W),x1=(int)cl(ceilf(fmaxf(x[0],fmaxf(x[1],x[2]))),0,W),y0=(int)cl(floorf(fminf(y[0],fminf(y[1],y[2]))),0,H),y1=(int)cl(ceilf(fmaxf(y[0],fmaxf(y[1],y[2]))),0,H);
  float d=(y[1]-y[2])*(x[0]-x[2])+(x[2]-x[1])*(y[0]-y[2]);if(fabsf(d)<1e-9f)continue;
  if(!twoside&&d<0)continue;
  for(int j=y0;j<y1;j++)for(int i=x0;i<x1;i++){float px=i+.5f,py=j+.5f;float w0=((y[1]-y[2])*(px-x[2])+(x[2]-x[1])*(py-y[2]))/d,w1=((y[2]-y[0])*(px-x[2])+(x[0]-x[2])*(py-y[2]))/d,w2=1-w0-w1;if(w0<0||w1<0||w2<0)continue;
   float z=1/(w0*iz[0]+w1*iz[1]+w2*iz[2]);int q=j*W+i;if(z>=zb[q])continue;zb[q]=z;w0*=iz[0]*z;w1*=iz[1]*z;w2*=iz[2]*z;
   float n[3],P[3];for(int m=0;m<3;m++){n[m]=w0*N[a*3+m]+w1*N[b*3+m]+w2*N[c*3+m];P[m]=w0*p[0][m]+w1*p[1][m]+w2*p[2][m];}
   float l=1/(sqrtf(n[0]*n[0]+n[1]*n[1]+n[2]*n[2])+1e-9f),pl=1/sqrtf(P[0]*P[0]+P[1]*P[1]+P[2]*P[2]);float vd[3]={-P[0]*pl,-P[1]*pl,-P[2]*pl};for(int m=0;m<3;m++)n[m]*=l;
   if(n[0]*vd[0]+n[1]*vd[1]+n[2]*vd[2]<0)for(int m=0;m<3;m++)n[m]=-n[m];
   float u=w0*U[a*2]+w1*U[b*2]+w2*U[c*2],v=w0*U[a*2+1]+w1*U[b*2+1]+w2*U[c*2+1];u-=floorf(u);v-=floorf(v);
   float fx=u*tw-.5f,fy=(1-v)*th-.5f;int ix=(int)floorf(fx),iy=(int)floorf(fy);fx-=ix;fy-=iy;float t[3]={0,0,0};
   for(int s=0;s<4;s++){int sx=((ix+(s&1))%tw+tw)%tw,sy=((iy+(s>>1))%th+th)%th;float ww=((s&1)?fx:1-fx)*((s>>1)?fy:1-fy);for(int m=0;m<3;m++)t[m]+=ww*powf(tex[(sy*tw+sx)*3+m]/255.f,2.2f);}
   static const float L[2][3]={{-0.45f,0.65f,-0.62f},{0.75f,0.2f,-0.45f}};static const float I[2]={1.5f,0.45f};
   float r=0.28f+0.1f*n[1],sp=0;for(int s=0;s<2;s++){float ll=1/sqrtf(L[s][0]*L[s][0]+L[s][1]*L[s][1]+L[s][2]*L[s][2]);float q0=(n[0]*L[s][0]+n[1]*L[s][1]+n[2]*L[s][2])*ll;if(q0>0){r+=q0*I[s];float h[3],hl=0;for(int m=0;m<3;m++){h[m]=L[s][m]*ll+vd[m];hl+=h[m]*h[m];}hl=1/sqrtf(hl);float nh=(n[0]*h[0]+n[1]*h[1]+n[2]*h[2])*hl;sp+=powf(cl(nh,0,1),gloss)*spec*I[s];}}
   for(int m=0;m<3;m++)col[q*3+m]=t[m]*r+sp;}}}
