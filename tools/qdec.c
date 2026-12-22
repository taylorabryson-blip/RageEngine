// Quadric edge-collapse decimation (Garland & Heckbert), Rage Engine 0.93.
// usage: qdec in.obj out.obj target_tris      (reads v / f lines, writes v / f)
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <math.h>

typedef struct { double m[10]; } SM;
typedef struct { double p[3]; SM q; int tstart, tcount, border; } Vtx;
typedef struct { int v[3]; double err[4]; int deleted, dirty; double n[3]; } Tri;
typedef struct { int tid, tvertex; } Ref;

static Vtx *V; static int nv, cv;
static Tri *T; static int nt, ct;
static Ref *R; static int nr, cr;

static void sm_plane(SM *s, double a, double b, double c, double d) {
    double *m = s->m; m[0]=a*a; m[1]=a*b; m[2]=a*c; m[3]=a*d; m[4]=b*b; m[5]=b*c; m[6]=b*d; m[7]=c*c; m[8]=c*d; m[9]=d*d;
}
static void sm_add(SM *a, const SM *b) { for (int i = 0; i < 10; i++) a->m[i] += b->m[i]; }
static double sm_det(const SM *s, int a11,int a12,int a13,int a21,int a22,int a23,int a31,int a32,int a33) {
    const double *m = s->m;
    return m[a11]*m[a22]*m[a33] + m[a13]*m[a21]*m[a32] + m[a12]*m[a23]*m[a31]
         - m[a13]*m[a22]*m[a31] - m[a11]*m[a23]*m[a32] - m[a12]*m[a21]*m[a33];
}
static double verr(const SM *s, double x, double y, double z) {
    const double *q = s->m;
    return q[0]*x*x + 2*q[1]*x*y + 2*q[2]*x*z + 2*q[3]*x + q[4]*y*y + 2*q[5]*y*z + 2*q[6]*y + q[7]*z*z + 2*q[8]*z + q[9];
}
static void sub(const double *a, const double *b, double *o) { o[0]=a[0]-b[0]; o[1]=a[1]-b[1]; o[2]=a[2]-b[2]; }
static void cross(const double *a, const double *b, double *o) { o[0]=a[1]*b[2]-a[2]*b[1]; o[1]=a[2]*b[0]-a[0]*b[2]; o[2]=a[0]*b[1]-a[1]*b[0]; }
static double dot(const double *a, const double *b) { return a[0]*b[0]+a[1]*b[1]+a[2]*b[2]; }
static void norm(double *a) { double l = sqrt(dot(a,a)); if (l > 0) { a[0]/=l; a[1]/=l; a[2]/=l; } }

static double cerr(int i1, int i2, double *p) {
    SM q = V[i1].q; sm_add(&q, &V[i2].q);
    int border = V[i1].border & V[i2].border;
    double det = sm_det(&q, 0,1,2, 1,4,5, 2,5,7);
    if (det != 0 && !border) {
        p[0] = -1/det * sm_det(&q, 1,2,3, 4,5,6, 5,7,8);
        p[1] =  1/det * sm_det(&q, 0,2,3, 1,5,6, 2,7,8);
        p[2] = -1/det * sm_det(&q, 0,1,3, 1,4,6, 2,5,8);
        return verr(&q, p[0], p[1], p[2]);
    }
    double *a = V[i1].p, *b = V[i2].p, c[3] = { (a[0]+b[0])/2, (a[1]+b[1])/2, (a[2]+b[2])/2 };
    double e1 = verr(&q, a[0],a[1],a[2]), e2 = verr(&q, b[0],b[1],b[2]), e3 = verr(&q, c[0],c[1],c[2]);
    double e = e1 < e2 ? (e1 < e3 ? e1 : e3) : (e2 < e3 ? e2 : e3);
    const double *s = e == e1 ? a : e == e2 ? b : c; memcpy(p, s, sizeof(double) * 3);
    return e;
}

static void push_ref(Ref r) { if (nr == cr) { cr = cr ? cr * 2 : 1024; R = realloc(R, sizeof(Ref) * cr); } R[nr++] = r; }

static int flipped(double *p, int i1, Vtx *v0, char *del) {
    for (int k = 0; k < v0->tcount; k++) {
        Tri *t = &T[R[v0->tstart + k].tid]; if (t->deleted) continue;
        int s = R[v0->tstart + k].tvertex, id1 = t->v[(s+1)%3], id2 = t->v[(s+2)%3];
        if (id1 == i1 || id2 == i1) { del[k] = 1; continue; }
        double d1[3], d2[3], n[3]; sub(V[id1].p, p, d1); norm(d1); sub(V[id2].p, p, d2); norm(d2);
        if (fabs(dot(d1, d2)) > 0.999) return 1;
        cross(d1, d2, n); norm(n); del[k] = 0;
        if (dot(n, t->n) < 0.2) return 1;
    }
    return 0;
}
static void update_tris(int i0, Vtx *v, char *del, int *dc) {
    double p[3];
    for (int k = 0; k < v->tcount; k++) {
        Ref r = R[v->tstart + k]; Tri *t = &T[r.tid]; if (t->deleted) continue;
        if (del[k]) { t->deleted = 1; (*dc)++; continue; }
        t->v[r.tvertex] = i0; t->dirty = 1;
        t->err[0] = cerr(t->v[0], t->v[1], p); t->err[1] = cerr(t->v[1], t->v[2], p); t->err[2] = cerr(t->v[2], t->v[0], p);
        t->err[3] = fmin(t->err[0], fmin(t->err[1], t->err[2]));
        push_ref(r);
    }
}
static void update_mesh(int it) {
    if (it > 0) { int dst = 0; for (int i = 0; i < nt; i++) if (!T[i].deleted) T[dst++] = T[i]; nt = dst; }
    for (int i = 0; i < nv; i++) { V[i].tstart = 0; V[i].tcount = 0; }
    for (int i = 0; i < nt; i++) for (int j = 0; j < 3; j++) V[T[i].v[j]].tcount++;
    int ts = 0; for (int i = 0; i < nv; i++) { V[i].tstart = ts; ts += V[i].tcount; V[i].tcount = 0; }
    if (cr < nt * 3) { cr = nt * 3; R = realloc(R, sizeof(Ref) * cr); } nr = nt * 3;
    for (int i = 0; i < nt; i++) for (int j = 0; j < 3; j++) { Vtx *v = &V[T[i].v[j]]; R[v->tstart + v->tcount].tid = i; R[v->tstart + v->tcount].tvertex = j; v->tcount++; }
    if (it == 0) {
        for (int i = 0; i < nv; i++) { memset(&V[i].q, 0, sizeof(SM)); V[i].border = 0; }
        for (int i = 0; i < nt; i++) {
            Tri *t = &T[i]; double e1[3], e2[3], n[3];
            sub(V[t->v[1]].p, V[t->v[0]].p, e1); sub(V[t->v[2]].p, V[t->v[0]].p, e2); cross(e1, e2, n); norm(n);
            memcpy(t->n, n, sizeof n);
            SM s; sm_plane(&s, n[0], n[1], n[2], -dot(n, V[t->v[0]].p));
            for (int j = 0; j < 3; j++) sm_add(&V[t->v[j]].q, &s);
        }
        for (int i = 0; i < nt; i++) {
            Tri *t = &T[i]; double p[3];
            for (int j = 0; j < 3; j++) t->err[j] = cerr(t->v[j], t->v[(j+1)%3], p);
            t->err[3] = fmin(t->err[0], fmin(t->err[1], t->err[2]));
        }
    }
}

int main(int argc, char **argv) {
    if (argc < 4) { fprintf(stderr, "usage: qdec in.obj out.obj target\n"); return 1; }
    FILE *f = fopen(argv[1], "r"); if (!f) return 2;
    char line[512];
    while (fgets(line, sizeof line, f)) {
        if (line[0] == 'v' && line[1] == ' ') {
            if (nv == cv) { cv = cv ? cv * 2 : 4096; V = realloc(V, sizeof(Vtx) * cv); }
            memset(&V[nv], 0, sizeof(Vtx)); sscanf(line + 2, "%lf %lf %lf", &V[nv].p[0], &V[nv].p[1], &V[nv].p[2]); nv++;
        } else if (line[0] == 'f' && line[1] == ' ') {
            if (nt == ct) { ct = ct ? ct * 2 : 4096; T = realloc(T, sizeof(Tri) * ct); }
            memset(&T[nt], 0, sizeof(Tri)); int a, b, c;
            if (sscanf(line + 2, "%d %d %d", &a, &b, &c) == 3) { T[nt].v[0] = a-1; T[nt].v[1] = b-1; T[nt].v[2] = c-1; nt++; }
        }
    }
    fclose(f);
    int target = atoi(argv[3]), dc = 0, tri0 = nt;
    char *del0 = NULL, *del1 = NULL; int dcap = 0;
    for (int it = 0; it < 100; it++) {
        if (tri0 - dc <= target) break;
        if (it % 5 == 0) update_mesh(it);
        for (int i = 0; i < nt; i++) T[i].dirty = 0;
        double thr = 0.000000001 * pow(it + 3.0, 7.0);
        for (int i = 0; i < nt; i++) {
            Tri *t = &T[i];
            if (t->err[3] > thr || t->deleted || t->dirty) continue;
            for (int j = 0; j < 3; j++) {
                if (t->err[j] >= thr) continue;
                int i0 = t->v[j], i1 = t->v[(j+1)%3];
                Vtx *v0 = &V[i0], *v1 = &V[i1];
                if (v0->border != v1->border) continue;
                double p[3]; cerr(i0, i1, p);
                int need = v0->tcount > v1->tcount ? v0->tcount : v1->tcount;
                if (need > dcap) { dcap = need * 2; del0 = realloc(del0, dcap); del1 = realloc(del1, dcap); }
                if (flipped(p, i1, v0, del0)) continue;
                if (flipped(p, i0, v1, del1)) continue;
                memcpy(v0->p, p, sizeof p); sm_add(&v0->q, &v1->q);
                int tstart = nr;
                update_tris(i0, v0, del0, &dc);
                update_tris(i0, v1, del1, &dc);
                int tcount = nr - tstart;
                if (tcount <= v0->tcount) { if (tcount) memmove(&R[v0->tstart], &R[tstart], sizeof(Ref) * tcount); }
                else v0->tstart = tstart;
                v0->tcount = tcount;
                break;
            }
            if (tri0 - dc <= target) break;
        }
    }
    // compact
    int *map = malloc(sizeof(int) * nv); for (int i = 0; i < nv; i++) map[i] = -1;
    int k = 0;
    for (int i = 0; i < nt; i++) if (!T[i].deleted) for (int j = 0; j < 3; j++) map[T[i].v[j]] = 1;
    for (int i = 0; i < nv; i++) if (map[i] >= 0) { map[i] = k; V[k] = V[i]; k++; }
    FILE *o = fopen(argv[2], "w");
    for (int i = 0; i < k; i++) fprintf(o, "v %.6f %.6f %.6f\n", V[i].p[0], V[i].p[1], V[i].p[2]);
    int out = 0;
    for (int i = 0; i < nt; i++) if (!T[i].deleted) { fprintf(o, "f %d %d %d\n", map[T[i].v[0]]+1, map[T[i].v[1]]+1, map[T[i].v[2]]+1); out++; }
    fclose(o);
    fprintf(stderr, "%d -> %d tris\n", tri0, out);
    return 0;
}
