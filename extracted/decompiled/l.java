/*
 * Decompiled with CFR 0.152.
 * 
 * Could not load the following classes:
 *  javax.microedition.lcdui.Graphics
 */
import java.io.DataInputStream;
import java.io.DataOutputStream;
import java.util.Vector;
import javax.microedition.lcdui.Graphics;

public final class l {
    public String a;
    public int b;
    public String c;
    public Object[] d;
    public short[] e;
    public short[] f;
    public short[] g;
    public short[] h;
    public short[] i = new short[5];
    public int j;
    public Vector k = new Vector();
    public boolean l;
    public int m;
    public int n;
    public boolean o;
    public boolean p = true;
    public boolean q;
    public boolean r = true;
    public boolean s;
    public int t;
    public int u;
    private int z;
    private int A;
    private int B;
    private int[] C = new int[4];
    private int D;
    private int E;
    public int v;
    public int w;
    public int x;
    private byte[] F;
    private byte[] G;
    public int y;
    private boolean H;
    private static int I = 40;

    public l(int n2, boolean bl) {
        byte[] byArray = new byte[10];
        byArray[0] = -1;
        byArray[1] = -1;
        byArray[2] = 1;
        byArray[3] = -1;
        byArray[4] = -1;
        byArray[5] = 1;
        byArray[6] = 1;
        byArray[7] = -1;
        this.F = byArray;
        this.G = new byte[]{3, -5, 4, -3, 2, -1};
        k k2 = a.a(n2);
        this.a = "fighter_" + k2.b[0];
        this.l = bl;
        this.m = k2.b[1];
        this.b = n2;
        this.c = k2.a;
        this.d = new Object[k2.b.length - 2];
        int n3 = 2;
        while (n3 < k2.b.length) {
            short[] sArray = new short[5];
            sArray[0] = k2.b[n3];
            sArray[2] = 100;
            sArray[3] = k2.b[n3];
            this.d[n3 - 2] = sArray;
            ++n3;
        }
        if (!bl) {
            this.a(1, 0, ac.c(this.a(0, 0)), true);
        }
        this.e = new short[80];
        this.f = new short[80];
        if (k2.c != null) {
            n3 = 0;
            while (n3 < k2.c.length) {
                this.e[k2.c[n3]] = k2.c[n3 + 1];
                n3 += 2;
            }
        }
        if (k2.d != null) {
            this.g = new short[bl ? k2.d.length : 32];
            n3 = 0;
            while (n3 < k2.d.length) {
                this.g[n3] = k2.d[n3];
                ++n3;
            }
        } else {
            this.g = new short[32];
        }
        this.h = k2.e;
    }

    public final void a(boolean bl) {
        int n2 = 0;
        while (n2 < this.e.length) {
            if (this.e[n2] < 0) {
                this.e[n2] = (short)(bl ? 0 : this.e[n2] + 1);
            }
            ++n2;
        }
    }

    public final short a(int n2, int n3) {
        return ((short[])this.d[n2])[n3];
    }

    public final void a(int n2, int n3, int n4, boolean bl) {
        int n5;
        int n6;
        short[] sArray;
        short[] sArray2 = (short[])this.d[n2];
        if (bl) {
            sArray = sArray2;
            n6 = n3;
            n5 = n4;
        } else {
            int n7 = n3;
            n6 = n7;
            sArray = sArray2;
            n5 = sArray2[n7] + (short)n4;
        }
        sArray[n6] = (short)n5;
    }

    private static void a(DataOutputStream dataOutputStream, short[] sArray) {
        try {
            int n2 = 0;
            while (n2 < sArray.length) {
                dataOutputStream.writeShort(sArray[n2]);
                ++n2;
            }
            return;
        }
        catch (Exception exception) {
            return;
        }
    }

    private static void a(DataInputStream dataInputStream, short[] sArray) {
        try {
            int n2 = 0;
            while (n2 < sArray.length) {
                sArray[n2] = dataInputStream.readShort();
                ++n2;
            }
            return;
        }
        catch (Exception exception) {
            return;
        }
    }

    public final void a(DataOutputStream dataOutputStream) {
        try {
            int n2 = 0;
            while (n2 < this.d.length) {
                l.a(dataOutputStream, (short[])this.d[n2]);
                ++n2;
            }
            l.a(dataOutputStream, this.e);
            l.a(dataOutputStream, this.g);
            l.a(dataOutputStream, this.i);
            dataOutputStream.writeBoolean(this.o);
            return;
        }
        catch (Exception exception) {
            return;
        }
    }

    public final void a(DataInputStream dataInputStream) {
        try {
            int n2 = 0;
            while (n2 < this.d.length) {
                l.a(dataInputStream, (short[])this.d[n2]);
                ++n2;
            }
            l.a(dataInputStream, this.e);
            l.a(dataInputStream, this.g);
            l.a(dataInputStream, this.i);
            this.o = dataInputStream.readBoolean();
            return;
        }
        catch (Exception exception) {
            return;
        }
    }

    public final void b(int n2, int n3) {
        this.t = this.A = n2;
        this.u = this.B = n3;
    }

    public final void a(int n2, m m2, int n3, boolean bl, int n4) {
        this.k.removeAllElements();
        int n5 = 0;
        while (n5 < m2.a) {
            l l2 = (l)m2.a(n5);
            if ((n3 == -1 && this.l == l2.l || n3 == -2 && this.l != l2.l || n3 == l2.n) && l2.o == bl && !l2.s) {
                int n6;
                int n7;
                int[] nArray;
                this.k.addElement(l2);
                int n8 = this.k.size() - 1;
                if (ac.a(100) < 93 || this.l == l2.l) {
                    if (ac.a(100) < 7) {
                        nArray = this.C;
                        n7 = n8;
                        n6 = 2;
                    } else {
                        nArray = this.C;
                        n7 = n8;
                        n6 = 1;
                    }
                } else {
                    nArray = this.C;
                    n7 = n8;
                    n6 = 0;
                }
                nArray[n7] = n6;
            }
            ++n5;
        }
        this.v = n2;
        this.w = n4;
        this.q = true;
        this.x = 0;
    }

    private static int a(l l2) {
        int n2 = l2.a(6, 3);
        if (l2.e[41] != 0) {
            n2 += l2.f[41];
        }
        return n2;
    }

    private static int b(l l2) {
        int n2 = l2.a(7, 3);
        if (l2.e[42] != 0) {
            n2 += l2.f[42];
        }
        return n2;
    }

    private void b(j j2) {
        block11: {
            block12: {
                l l2;
                l l3;
                block10: {
                    l3 = (l)this.k.elementAt(0);
                    if (this.x == 2) {
                        String string = this.C[0] > 1 ? "\u594b\u529b\u653b\u51fb" : "\u653b\u51fb";
                        j2.g.a(String.valueOf(this.c) + string + l3.c);
                        if (this.C[0] == 0) {
                            j2.g.a(String.valueOf(l3.c) + "\u95ea\u8fc7\u4e86\u653b\u51fb");
                        }
                    }
                    if (!this.l) break block10;
                    if (this.x > 2 && this.x < 8 && this.C[0] != 0) {
                        j2.j = this.F[(this.x - 3) * 2];
                        j2.k = this.F[(this.x - 3) * 2 + 1];
                    }
                    if (this.x != 8) break block11;
                    if (this.C[0] > 0) {
                        String string;
                        StringBuffer stringBuffer;
                        m m2;
                        l3.c(this);
                        if (l3.D > 0) {
                            m2 = j2.g;
                            stringBuffer = new StringBuffer(String.valueOf(l3.c));
                            string = "\u4f53\u529b\u56de\u590d";
                        } else {
                            m2 = j2.g;
                            stringBuffer = new StringBuffer(String.valueOf(l3.c));
                            string = "\u4f53\u529b\u51cf\u5c11";
                        }
                        m2.a(stringBuffer.append(string).append(Math.abs(l3.D)).toString());
                    }
                    l2 = l3;
                    break block12;
                }
                if (this.x != 3) break block11;
                if (this.C[0] > 0) {
                    l3.c(this);
                    l3.H = this.C[0] != 1;
                    l3.z = 1;
                }
                l2 = l3;
            }
            l2.x = 0;
            this.q = false;
        }
    }

    private void c(l l2) {
        int n2 = -((l.a(l2) - l.b(this)) * 13 * l2.C[0] / 10);
        if (n2 > -1) {
            n2 = -1;
        }
        n2 = ac.a(n2 + this.a(3, 0), (int)this.a(2, 3));
        this.D = n2 - this.a(3, 0);
        this.a(3, 0, n2, true);
        int n3 = 0;
        while (n3 < 10) {
            if (l2.e[n3] > 0 && this.e[n3 + 10] < 1 && ac.a(100) < 30) {
                this.e[n3 + 10] = -l2.e[n3];
                this.f[n3 + 10] = l2.f[n3];
            }
            ++n3;
        }
    }

    private void c(j j2) {
        l l2;
        int n2;
        z z2 = a.d(this.w);
        l l3 = (l)this.k.elementAt(0);
        if (this.x == 2) {
            j2.g.a(String.valueOf(this.c) + "\u65bd\u5c55" + z2.c);
            n2 = 0;
            while (n2 < this.k.size()) {
                l2 = (l)this.k.elementAt(n2);
                if (this.C[n2] == 0) {
                    j2.g.a(String.valueOf(l2.c) + "\u95ea\u8fc7\u4e86" + z2.c);
                }
                ++n2;
            }
        }
        if (!l3.l && this.x > 2 && this.x < 9) {
            boolean bl = j2.i = (this.x - 3) % 2 == 0;
        }
        if (l3.l && this.x == 3 || !l3.l && this.x == 9) {
            n2 = 0;
            while (n2 < this.k.size()) {
                l2 = (l)this.k.elementAt(n2);
                if (this.C[n2] > 0) {
                    l2.a(z2);
                    if (!l2.l) {
                        if (l2.D > 0) {
                            j2.g.a(String.valueOf(l2.c) + "\u4f53\u529b\u56de\u590d" + Math.abs(l2.D));
                        }
                        if (l2.D < 0) {
                            j2.g.a(String.valueOf(l2.c) + "\u4f53\u529b\u51cf\u5c11" + Math.abs(l2.D));
                        }
                    } else {
                        l2.z = z2.g[1];
                    }
                }
                l2.x = 0;
                ++n2;
            }
            this.q = false;
            this.a(5, 0, -z2.g[2], false);
        }
    }

    public final void a(z z2) {
        int n2 = 0;
        if (z2.g[3] > 0) {
            n2 = z2.g[3];
            if ((z2.b - 20) % 4 > 1) {
                this.o = false;
            }
        }
        if (z2.g[3] < 0 && (n2 = -(Math.abs(z2.g[3]) - this.a(7, 3) / 10)) > -1) {
            n2 = -1;
        }
        n2 = ac.a(n2 + this.a(3, 0), (int)this.a(2, 3));
        this.D = n2 - this.a(3, 0);
        this.a(3, 0, n2, true);
        this.c(z2);
    }

    private void d(j j2) {
        z z2 = a.d(this.w);
        this.k.elementAt(0);
        if (this.x == 2) {
            j2.g.a(String.valueOf(this.c) + "\u4f7f\u7528" + z2.c);
        }
        if (this.x == 3) {
            int n2 = 0;
            while (n2 < this.k.size()) {
                l l2 = (l)this.k.elementAt(n2);
                l2.b(z2);
                if (l2.D > 0) {
                    j2.g.a(String.valueOf(l2.c) + "\u4f53\u529b\u56de\u590d" + l2.D);
                }
                if (l2.E > 0) {
                    j2.g.a(String.valueOf(l2.c) + "\u6cd5\u529b\u56de\u590d" + l2.E);
                }
                l2.x = 0;
                ++n2;
            }
            a.a(z2.a, -1);
            this.q = false;
        }
    }

    public final void b(z z2) {
        int n2;
        if (z2.b % 4 > 1) {
            this.o = false;
        }
        if (z2.g[2] != 0) {
            n2 = ac.a(this.a(3, 0) + z2.g[2], (int)this.a(2, 3));
            this.D = n2 - this.a(3, 0);
            this.a(3, 0, n2, true);
        }
        if (z2.g[3] != 0) {
            n2 = ac.a(this.a(5, 0) + z2.g[3], (int)this.a(4, 3));
            this.E = n2 - this.a(5, 0);
            this.a(5, 0, n2, true);
        }
        this.c(z2);
    }

    public final void a(z z2, boolean bl) {
        if (z2 == null) {
            return;
        }
        int n2 = -1;
        if (bl) {
            if (this.i[z2.b - 10] > 0) {
                this.a(a.d(this.i[z2.b - 10]), false);
            }
            n2 = 1;
        }
        z2.i = (byte)(z2.i + n2);
        int n3 = z2.b - 10;
        this.i[n3] = (short)(this.i[n3] + n2 * z2.a);
        short[] sArray = z2.g;
        int n4 = 2;
        while (sArray != null && n4 < sArray.length) {
            this.a(sArray[n4], sArray[n4 + 2], sArray[n4 + 1] * n2, false);
            this.a(sArray[n4], 3, (this.a(sArray[n4], 0) + this.a(sArray[n4], 1)) * this.a(sArray[n4], 2) / 100, true);
            n4 += 3;
        }
        if (this.a(3, 0) > this.a(2, 3)) {
            this.a(3, 0, this.a(2, 3), true);
        }
        if (this.a(5, 0) > this.a(4, 3)) {
            this.a(5, 0, this.a(4, 3), true);
        }
        this.c(z2);
    }

    private void c(z z2) {
        int n2 = 0;
        while (z2.f != null && n2 < z2.f.length) {
            short s2 = z2.f[n2];
            this.f[s2] = z2.f[n2 + 1];
            this.e[s2] = z2.f[n2 + 2];
            n2 += 3;
        }
    }

    public final void a(j j2) {
        if (this.q) {
            switch (this.v) {
                case 1: {
                    this.b(j2);
                    break;
                }
                case 2: {
                    this.c(j2);
                    break;
                }
                case 3: {
                    this.d(j2);
                }
            }
        }
        if (this.z == 0) {
            if (this.D != 0 && this.a(3, 0) == 0) {
                String string;
                StringBuffer stringBuffer;
                m m2;
                this.o = true;
                this.p = false;
                if (this.l) {
                    m2 = j2.g;
                    stringBuffer = new StringBuffer(String.valueOf(this.c));
                    string = "\u88ab\u6d88\u706d\u4e86";
                } else {
                    m2 = j2.g;
                    stringBuffer = new StringBuffer(String.valueOf(this.c));
                    string = "\u884c\u52a8\u4e0d\u80fd";
                }
                m2.a(stringBuffer.append(string).toString());
            }
            this.E = 0;
            this.D = 0;
        }
        ++this.x;
    }

    public final boolean a() {
        return this.q || this.z != 0 || this.D != 0 || this.E != 0;
    }

    public final void a(Graphics graphics) {
        int n2;
        int n3;
        int n4;
        Graphics graphics2;
        int n5;
        block16: {
            block18: {
                int n6;
                Graphics graphics3;
                d d2;
                int n7;
                block19: {
                    int n8;
                    d d3;
                    block17: {
                        if (!this.p) {
                            return;
                        }
                        d d4 = a.a(this.a);
                        d4.a(graphics, this.A - d4.a() / 2, this.B - 3 - d4.b());
                        if (this.z == 0) break block16;
                        d3 = null;
                        if (this.z != 1) break block17;
                        if (this.D < 0 && this.x < 7) {
                            this.A += this.G[this.x - 1];
                        }
                        d3 = a.a(this.H ? "effect_62" : "effect_61");
                        n5 = this.t - d3.a() / 2;
                        n7 = this.u - 26 - d3.b() / 2;
                        if (this.x == 1 || this.x == 2) {
                            d3.a(graphics, 0, n5, n7);
                        }
                        if (this.x != 3 && this.x != 4) break block18;
                        d2 = d3;
                        graphics3 = graphics;
                        n6 = 1;
                        break block19;
                    }
                    d3 = a.a("effect_" + this.z);
                    n5 = this.t - d3.a() / 2;
                    n7 = this.u - 26 - d3.b() / 2;
                    if (this.z == 11 || this.z == 12 || this.z == 31 || this.z == 51) {
                        n7 = this.u - d3.b() - 3;
                    }
                    if (this.x >= 9) break block18;
                    if (this.z == 41 || this.z == 42 || this.z == 43) {
                        d2 = d3;
                        graphics3 = graphics;
                        n8 = (this.x + 1) / 5;
                    } else {
                        d2 = d3;
                        graphics3 = graphics;
                        n8 = this.x + 1;
                    }
                    n6 = n8 % 2;
                }
                d2.a(graphics3, n6, n5, n7);
            }
            if (this.x >= 10) {
                this.z = 0;
            }
        }
        graphics.setClip(0, 0, 176, 220);
        graphics.setColor(10032652);
        graphics.fillRect(this.t - 20, this.u, I, 3);
        if (this.D != 0 && this.x < 10) {
            int n9;
            int n10;
            int n11;
            int n12 = this.D > 0 ? 0xFFFF00 : 0xFF0000;
            graphics.setColor(n12);
            ac.a(graphics, this.t, this.u - 56 - this.x, this.D, 1, false);
            graphics.setColor(15255650);
            n5 = this.a(3, 0);
            if (this.D > 0) {
                n11 = n5;
                n10 = this.D * (10 - this.x);
                n9 = 10;
            } else {
                n11 = n5;
                n10 = this.D;
                n9 = this.x;
            }
            n5 = (n11 - n10 / n9) * 40 / this.a(2, 3);
            if (n5 < 1 && this.a(3, 0) != 0) {
                n5 = 1;
            }
            graphics2 = graphics;
            n4 = this.t - I / 2;
            n3 = this.u;
            n2 = n5;
        } else {
            graphics.setColor(15255650);
            int n13 = this.a(3, 0) * 40 / this.a(2, 3);
            if (n13 < 1 && this.a(3, 0) != 0) {
                n13 = 1;
            }
            graphics2 = graphics;
            n4 = this.t - 20;
            n3 = this.u;
            n2 = n13;
        }
        graphics2.fillRect(n4, n3, n2, 3);
    }
}

