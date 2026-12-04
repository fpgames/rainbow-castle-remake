/*
 * Decompiled with CFR 0.152.
 * 
 * Could not load the following classes:
 *  javax.microedition.lcdui.Graphics
 */
import java.io.DataInputStream;
import java.util.Vector;
import javax.microedition.lcdui.Graphics;

public final class h
extends u {
    public int e;
    public String f = "";
    public int g;
    public int h;
    public int i;
    public byte[] j;
    public byte[] k;
    public byte[] l;
    private Vector x = new Vector();
    public byte[] m;
    private Object[] y;
    public short[] n;
    private byte[] z;
    public int o;
    public boolean p;
    public short[] q;
    public Object[] r;
    public Vector s = new Vector();
    public Vector t = new Vector();
    public int u;
    public int v;
    public g w;
    private boolean A;
    private int B;
    private Vector C = new Vector();
    private int D;
    private int E;
    private int F;
    private int G;
    private int H;
    private int I;
    private int J;
    private int K;
    private int L;
    private int M;
    private int N;
    private boolean O = true;
    private int P = 0;
    private static String[] Q = new String[]{"effect_11", "effect_12", "effect_13", "effect_14", "effect_21", "effect_22", "effect_23", "effect_31", "effect_32", "effect_33", "effect_41", "effect_42", "effect_43", "effect_51", "effect_61", "effect_62"};

    public h(ad ad2) {
        super(ad2);
    }

    public final void a(boolean bl) {
        if (bl) {
            this.P = 0;
            this.D = 0;
            this.O = true;
        }
    }

    public final void a(DataInputStream dataInputStream, int n2, int n3, int n4, int n5) {
        Object object;
        int n6;
        ab.a().b();
        this.t.removeAllElements();
        this.x.removeAllElements();
        this.r = null;
        this.y = null;
        this.l = null;
        this.k = null;
        this.j = null;
        System.gc();
        this.e = n2;
        Vector<String> vector = new Vector<String>();
        try {
            int n7;
            this.f = "mappic_" + dataInputStream.readUnsignedByte();
            vector.addElement(this.f);
            ac.a("/mapdata.bin", dataInputStream.readUnsignedByte());
            this.a(ac.d);
            ac.d = null;
            System.gc();
            this.n = ac.d(dataInputStream);
            if (this.n != null) {
                this.z = new byte[this.n.length / 2];
                n6 = 0;
                n7 = 0;
                while (n6 < this.n.length / 2) {
                    this.z[n6] = (byte)(n7 + this.n[n6 * 2 + 2]);
                    n7 = this.z[n6];
                    ++n6;
                }
            }
            this.p = dataInputStream.readBoolean();
            this.y = h.b(dataInputStream);
            this.r = ac.b(dataInputStream);
            n6 = dataInputStream.readInt();
            this.q = new short[n6 * 2];
            n7 = 0;
            while (n7 < n6) {
                short s2;
                short s3;
                byte by = dataInputStream.readByte();
                String string = ac.a(dataInputStream);
                this.q[n7 * 2] = s3 = dataInputStream.readShort();
                this.q[n7 * 2 + 1] = s2 = dataInputStream.readShort();
                byte by2 = dataInputStream.readByte();
                byte by3 = dataInputStream.readByte();
                byte by4 = dataInputStream.readByte();
                byte by5 = dataInputStream.readByte();
                ae ae2 = a.c(ac.a(dataInputStream));
                String string2 = "sprite_" + ac.a(dataInputStream);
                vector.addElement(string2);
                af af2 = a.d(ac.a(dataInputStream));
                m m2 = ac.c(dataInputStream);
                byte by6 = dataInputStream.readByte();
                Object[] objectArray = ac.b(dataInputStream);
                g g2 = new g(by, string, s3, s2, by2, by3, by4, by5, ae2, string2, af2, m2, by6, objectArray);
                g2.a(this.g, this.h, this.l);
                this.t.addElement(g2);
                ++n7;
            }
            vector.addElement(this.a.f);
            object = new g(0, ((l)this.a.d.elementAt((int)0)).c, n3, n4, (byte)n5, 0, this.a.h, 2, a.c(this.a.g), this.a.f, a.d("manual"), null, 0, null);
            ((g)object).a(this.g, this.h, this.l);
            this.t.addElement(object);
            this.w = object;
            this.d();
            dataInputStream.close();
        }
        catch (Exception exception) {}
        System.gc();
        n6 = 0;
        while (n6 < this.s.size()) {
            if (vector.indexOf(this.s.elementAt(n6)) == -1) {
                a.b((String)this.s.elementAt(n6));
                this.s.removeElementAt(n6--);
            }
            ++n6;
        }
        System.gc();
        if (this.n != null) {
            n6 = 0;
            while (n6 < Q.length) {
                a.a("/effect.bin", Q[n6], 2);
                ++n6;
            }
            a.a("/other/14.png", "smallnum", 11);
            n6 = 0;
            while (n6 < this.a.d.size()) {
                object = (l)this.a.d.elementAt(n6);
                a.a("/fighter.bin", ((l)object).a);
                ++n6;
            }
        } else {
            n6 = 0;
            while (n6 < Q.length) {
                a.b(Q[n6]);
                ++n6;
            }
            a.b("smallnum");
            n6 = 0;
            while (n6 < this.a.d.size()) {
                object = (l)this.a.d.elementAt(n6);
                a.b(((l)object).a);
                ++n6;
            }
        }
        System.gc();
        n6 = 0;
        while (n6 < vector.size()) {
            int n8;
            int n9;
            Object object2;
            String string;
            object = (String)vector.elementAt(n6);
            if (((String)object).indexOf("mappic") > -1) {
                string = "/mappic.bin";
                object2 = object;
                n9 = 16;
                n8 = 16;
            } else {
                string = "/sprite.bin";
                object2 = object;
                n9 = 16;
                n8 = 24;
            }
            a.a(string, (String)object2, n9, n8);
            if (this.s.indexOf(object) == -1) {
                this.s.addElement(object);
            }
            ++n6;
        }
        System.gc();
        this.b();
        this.P = 0;
        this.D = 0;
        this.O = true;
    }

    private void a(DataInputStream dataInputStream) {
        try {
            this.g = dataInputStream.readInt();
            this.h = dataInputStream.readInt();
            this.i = dataInputStream.readByte();
            int n2 = this.g * this.h;
            this.j = new byte[n2];
            dataInputStream.readFully(this.j, 0, this.g * this.h);
            if (this.i > 2) {
                this.k = new byte[n2];
                dataInputStream.readFully(this.k, 0, this.g * this.h);
            }
            this.l = new byte[n2];
            dataInputStream.readFully(this.l, 0, this.g * this.h);
            int n3 = dataInputStream.readByte();
            if (n3 > 0) {
                this.x.removeAllElements();
                this.m = new byte[n3 + 1];
                int n4 = 0;
                while (n4 < n3) {
                    byte[] byArray = new byte[dataInputStream.readByte() + 1];
                    int n5 = 0;
                    while (n5 < byArray.length) {
                        byArray[n5] = dataInputStream.readByte();
                        ++n5;
                    }
                    this.x.addElement(byArray);
                    ++n4;
                }
            }
            dataInputStream.close();
            return;
        }
        catch (Exception exception) {
            return;
        }
    }

    private static Object[] b(DataInputStream dataInputStream) {
        String string = ac.a(dataInputStream);
        if (string != null && string.length() > 0) {
            Object[] objectArray = ac.a(string, '$', '#');
            int n2 = objectArray.length;
            Object[] objectArray2 = new Object[n2];
            int n3 = 0;
            while (n3 < n2) {
                Object[] objectArray3 = ac.a(((String[])objectArray[n3])[0], '/', ',');
                Object[] objectArray4 = new Object[objectArray3.length];
                int n4 = 0;
                while (n4 < objectArray3.length) {
                    String[] stringArray = (String[])objectArray3[n4];
                    short[] sArray = new short[2];
                    short[] sArray2 = sArray;
                    sArray[0] = (short)Integer.parseInt(stringArray[0]);
                    sArray2[1] = (short)Integer.parseInt(stringArray[1]);
                    objectArray4[n4] = sArray2;
                    ++n4;
                }
                Object[] objectArray5 = ac.a(((String[])objectArray[n3])[1], ';', ' ');
                objectArray2[n3] = new aa(objectArray4, objectArray5);
                ++n3;
            }
            return objectArray2;
        }
        return null;
    }

    public final Object[] a(int n2, int n3) {
        if (this.y != null) {
            int n4 = 0;
            while (n4 < this.y.length) {
                Object[] objectArray = ((aa)this.y[n4]).a(n2, n3);
                if (objectArray != null) {
                    return objectArray;
                }
                ++n4;
            }
        }
        return null;
    }

    public final void a(String string) {
        g g2 = this.c(0);
        if (g2 != null) {
            g2.K = string;
            if (this.s.indexOf(string) == -1) {
                a.a("/sprite.bin", string, 16, 24);
                this.s.addElement(string);
            }
        }
    }

    public final void b() {
        this.o = ac.a(6) + 16;
    }

    public final void a(int n2, int n3, int n4) {
        if (!this.A) {
            this.E = n2;
            this.F = n3;
            this.B = n4;
            this.w = null;
            this.A = true;
            ++this.a.a;
        }
    }

    public final void a(g g2) {
        if (this.t.indexOf(g2) < 0) {
            this.t.addElement(g2);
        }
    }

    public final void b(int n2) {
        g g2 = this.c(n2);
        if (g2 != null) {
            g2.a();
            this.t.removeElementAt(this.t.indexOf(g2));
        }
    }

    public final g c(int n2) {
        int n3 = 0;
        while (n3 < this.t.size()) {
            g g2 = (g)this.t.elementAt(n3);
            if (g2.h == n2) {
                return g2;
            }
            ++n3;
        }
        return null;
    }

    public final void b(boolean bl) {
        int n2 = 0;
        while (n2 < this.t.size()) {
            ((g)this.t.elementAt((int)n2)).J = bl;
            ++n2;
        }
    }

    public final void c() {
        if (this.n != null && this.o-- < 0) {
            int n2;
            int n3;
            Object[] objectArray;
            this.b();
            int n4 = ac.a(3) + 1;
            Object[] objectArray2 = new String[n4 + 5];
            Object[] objectArray3 = objectArray2;
            objectArray2[0] = "fight";
            objectArray3[1] = "1";
            objectArray3[2] = "1";
            int n5 = this.a.c();
            if (n5 == 0) {
                objectArray = objectArray3;
                n3 = 3;
                n2 = this.n[0];
            } else {
                objectArray = objectArray3;
                n3 = 3;
                n2 = n5;
            }
            objectArray[n3] = String.valueOf(n2);
            objectArray3[4] = String.valueOf(n4);
            int n6 = 0;
            while (n6 < n4) {
                int n7 = ac.a(120 - n4 * 20);
                int n8 = 0;
                while (n8 < this.z.length) {
                    if (n7 < this.z[n8]) {
                        objectArray3[n6 + 5] = String.valueOf(this.n[n8 * 2 + 1]);
                        break;
                    }
                    ++n8;
                }
                ++n6;
            }
            n.b();
            this.a.a(objectArray3, false);
        }
    }

    private void b(int n2, int n3) {
        block10: {
            int n4;
            block9: {
                h h2;
                int n5;
                block8: {
                    int n6;
                    h h3;
                    this.M = this.u;
                    this.N = this.v;
                    int n7 = this.g * 16;
                    if (n7 <= 176) {
                        h3 = this;
                        n6 = (176 - n7) / 2;
                    } else {
                        this.u += n2;
                        if (this.u > 0) {
                            this.u = 0;
                        }
                        if (this.u + n7 < 176) {
                            h3 = this;
                            n6 = h3.u = 176 - n7;
                        }
                    }
                    if ((n5 = this.h * 16) > 220) break block8;
                    h2 = this;
                    n4 = (220 - n5) / 2;
                    break block9;
                }
                this.v += n3;
                if (this.v > 0) {
                    this.v = 0;
                }
                if (this.v + n5 >= 220) break block10;
                h2 = this;
                n4 = 220 - n5;
            }
            h2.v = n4;
        }
    }

    private void d() {
        int n2 = 88 - this.u - this.w.b - 8;
        int n3 = 110 - this.v - this.w.c - 12;
        if (n2 != 0 || n3 != 0) {
            this.b(n2, n3);
        }
    }

    private boolean e() {
        int n2;
        int n3;
        int n4 = 88 - this.u - this.E;
        int n5 = 110 - this.v - this.F;
        if (this.B > 0) {
            if (this.G == n4 && this.H == n5 || n4 == 0 && n5 == 0) {
                return true;
            }
            if (Math.abs(n4) >= Math.abs(n5)) {
                n3 = Math.abs(n4) > this.B ? ac.b(n4) * this.B : n4;
                n2 = n5 * n3 / n4;
            } else {
                n2 = Math.abs(n5) > this.B ? ac.b(n5) * this.B : n5;
                n3 = n4 * n2 / n5;
            }
        } else {
            this.b(n4, n5);
            return true;
        }
        this.b(n3, n2);
        this.G = n4;
        this.H = n5;
        return false;
    }

    public final void a(int n2, int n3, int n4, int n5) {
        block5: {
            byte[] byArray;
            byte[] byArray2;
            switch (n2) {
                case 0: {
                    byArray2 = this.j;
                    if (n5 > 0) {
                        int n6 = this.u + (n3 + 1) * 16;
                        int n7 = this.v + (n4 + 1) * 16;
                        a.a(this.f).a(ac.b[this.P], n5, n6, n7);
                    }
                    break block5;
                }
                case 1: {
                    byArray = this.k;
                    break;
                }
                default: {
                    byArray = this.l;
                }
            }
            byArray2 = byArray;
        }
        byArray2[n4 * this.g + n3] = (byte)n5;
    }

    private void a(Graphics graphics, d d2, boolean bl, int n2, int n3, int n4) {
        int n5 = n4 * 16;
        int n6 = n2;
        while (n6 < n3) {
            block4: {
                int n7;
                int n8;
                int n9;
                byte by;
                Graphics graphics2;
                d d3;
                block5: {
                    byte by2;
                    block3: {
                        if (!bl) break block3;
                        by2 = this.j[n4 * this.g + n6];
                        if (by2 <= 0) break block4;
                        d3 = d2;
                        graphics2 = graphics;
                        by = by2;
                        n9 = this.u + n6 * 16;
                        n8 = this.v;
                        n7 = n5;
                        break block5;
                    }
                    by2 = this.j[n6 * this.g + n4];
                    if (by2 <= 0) break block4;
                    d3 = d2;
                    graphics2 = graphics;
                    by = by2;
                    n9 = this.u + n5;
                    n8 = this.v;
                    n7 = n6 * 16;
                }
                d3.a(graphics2, by, n9, n8 + n7);
            }
            ++n6;
        }
    }

    private void a(Graphics graphics, d d2, byte[] byArray) {
        byte by = 0;
        int n2 = 0;
        int n3 = this.I * 16;
        int n4 = 0;
        int n5 = this.v + this.K * 16;
        int n6 = this.K;
        while (n6 < this.L) {
            n4 = this.u + n3;
            n2 = n6 * this.g;
            int n7 = this.I;
            while (n7 < this.J) {
                by = byArray[n2 + n7];
                if (by > 0) {
                    d2.a(graphics, by, n4, n5);
                }
                n4 += 16;
                ++n7;
            }
            n5 += 16;
            ++n6;
        }
    }

    public final void a() {
        int n2;
        if (this.m != null) {
            n2 = 0;
            while (n2 < this.x.size()) {
                byte[] byArray = (byte[])this.x.elementAt(n2);
                this.m[n2 + 1] = byArray[this.D / byArray[0] % (byArray.length - 1) + 1];
                ++n2;
            }
            ++this.D;
        }
        if (this.A) {
            if (this.e()) {
                this.A = false;
                --this.a.a;
            }
        } else if (this.w != null) {
            this.d();
        }
        n2 = 0;
        while (n2 < this.t.size()) {
            ((g)this.t.elementAt(n2)).c();
            ++n2;
        }
    }

    public final void a(Graphics graphics) {
        int n2;
        int n3;
        d d2 = a.a(this.f);
        int n4 = (this.P + 1) % 2;
        Graphics graphics2 = ac.b[this.P];
        graphics2.setClip(0, 0, 176, 220);
        graphics2.setColor(0);
        graphics2.fillRect(0, 0, 176, 220);
        if (d2 != null) {
            this.I = (0 - this.u) / 16;
            if (this.I < 0) {
                this.I = 0;
            }
            this.J = this.g - ((this.g - this.I) * 16 - 176) / 16 + 1;
            if (this.J > this.g) {
                this.J = this.g;
            }
            this.K = (0 - this.v) / 16;
            if (this.K < 0) {
                this.K = 0;
            }
            this.L = this.h - ((this.h - this.K) * 16 - 220) / 16 + 1;
            if (this.L > this.h) {
                this.L = this.h;
            }
            if (Math.abs(this.M - this.u) > 16 || Math.abs(this.N - this.v) > 16) {
                this.O = true;
            }
            if (this.O) {
                this.a(graphics2, d2, this.j);
                this.O = false;
            } else {
                n3 = this.u - this.M;
                n2 = this.v - this.N;
                graphics2.drawImage(ac.a[n4], n3, n2, 0);
                if (n3 < 0) {
                    this.a(graphics2, d2, false, this.K, this.L, this.J - 1);
                    this.a(graphics2, d2, false, this.K, this.L, this.J - 2);
                }
                if (n3 > 0) {
                    this.a(graphics2, d2, false, this.K, this.L, this.I);
                    this.a(graphics2, d2, false, this.K, this.L, this.I + 1);
                }
                if (n2 < 0) {
                    this.a(graphics2, d2, true, this.I, this.J, this.L - 1);
                    this.a(graphics2, d2, true, this.I, this.J, this.L - 2);
                }
                if (n2 > 0) {
                    this.a(graphics2, d2, true, this.I, this.J, this.K);
                    this.a(graphics2, d2, true, this.I, this.J, this.K + 1);
                }
            }
            this.M = this.u;
            this.N = this.v;
        }
        graphics.drawImage(ac.a[this.P], 0, 0, 0);
        this.C.removeAllElements();
        int n5 = 0;
        while (n5 < this.t.size()) {
            g g2 = (g)this.t.elementAt(n5);
            d d3 = a.a(g2.K);
            int n6 = d3.a();
            int n7 = d3.b();
            n3 = this.u + g2.b - (n6 - 16) / 2;
            n2 = this.v + g2.c - n7 + 16;
            if (n3 > -n6 && n3 < 176 && n2 > -n7 && n2 < 220) {
                int n8 = 0;
                while (n8 < this.C.size()) {
                    g g3 = (g)this.C.elementAt(n8);
                    if (!g3.k && !g2.k && g3.c > g2.c || g3.k && g2.k && g3.h > g2.h || g3.k && !g2.k) break;
                    ++n8;
                }
                this.C.insertElementAt(g2, n8);
            }
            ++n5;
        }
        n5 = 0;
        while (n5 < this.C.size()) {
            ((g)this.C.elementAt(n5)).a(graphics, this.u, this.v);
            ++n5;
        }
        if (this.k != null) {
            this.a(graphics, d2, this.k);
        }
        graphics.setClip(0, 0, 176, 220);
        this.P = n4;
    }
}

