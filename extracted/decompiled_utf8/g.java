/*
 * Decompiled with CFR 0.152.
 * 
 * Could not load the following classes:
 *  javax.microedition.lcdui.Graphics
 */
import javax.microedition.lcdui.Graphics;

public final class g {
    public boolean a = true;
    public int b;
    public int c;
    public int d;
    public int e;
    public byte[] f;
    public Object[] g;
    public int h;
    public String i;
    public byte j;
    public boolean k;
    private af R;
    public m l;
    public byte m;
    public boolean n;
    public boolean o = true;
    public boolean p;
    public short q;
    public short r;
    public short s;
    public short t;
    public short u;
    public short v;
    public short w;
    public short x;
    public boolean y;
    public boolean z;
    public byte A;
    public short B;
    public short C;
    public byte D;
    public byte E;
    public boolean F;
    public byte G;
    public byte H;
    public boolean I;
    public boolean J = true;
    private ae S;
    public String K;
    public byte L;
    private byte T;
    public byte M;
    public byte N;
    public byte O;
    public byte P = 1;
    public b Q = new b();

    public g(int n2, String string, int n3, int n4, byte by, byte by2, byte by3, byte by4, ae ae2, String string2, af af2, m m2, byte by5, Object[] objectArray) {
        byte by6;
        g g2;
        this.h = n2;
        this.i = string;
        this.b = n3 * 16;
        this.c = n4 * 16;
        this.E = by;
        this.a(by);
        this.b(by2);
        this.a(ae2);
        if (ae2.a.equals("1*1*1")) {
            this.j = by3;
            g2 = this;
            by6 = by4;
        } else {
            this.j = t.a[by3];
            g2 = this;
            by6 = t.b[by4];
        }
        g2.M = by6;
        this.K = string2;
        this.a(af2);
        this.a(m2);
        this.m = by5;
        this.g = objectArray;
        this.R = af2;
    }

    public final void a(int n2, int n3, byte[] byArray) {
        this.d = n2;
        this.e = n3;
        this.f = byArray;
        this.R.b(this);
    }

    public final void a(af af2) {
        this.R = af2;
        this.q = (short)(this.b / 16);
        this.r = (short)(this.c / 16);
        this.D = 0;
    }

    public final void a(m m2) {
        this.l = m2;
        this.n = false;
    }

    public final void a(ae ae2) {
        this.S = ae2;
        this.d();
    }

    public final void a(int n2) {
        this.F = true;
        this.G = (byte)n2;
        this.H = this.E;
    }

    public final void a() {
        this.f[this.v * this.d + this.u] = (byte)this.C;
    }

    public final void a(int n2, int n3, byte by) {
        this.a();
        this.b = n2 * 16;
        this.c = n3 * 16;
        this.R.b(this);
        this.E = by;
        this.a(by);
    }

    public final void b() {
        this.p = true;
    }

    private void d() {
        this.Q.a = this.L * 100 + this.T;
        this.N = 0;
        this.P = 1;
    }

    public final void a(byte by) {
        if (by != this.L && by >= 0 && by < 4) {
            this.L = by;
            this.d();
        }
    }

    public final void b(byte by) {
        if (by != this.T && by >= 0 && by < 2) {
            this.T = by;
            this.d();
        }
    }

    public final void c() {
        if (this.J && this.R != null) {
            this.R.c(this);
        }
        if (this.S != null) {
            this.S.a(this);
        }
    }

    public final void a(Graphics graphics, int n2, int n3) {
        if (this.a && this.S != null) {
            this.S.a(graphics, n2 + this.b, n3 + this.c, this);
        }
    }
}

