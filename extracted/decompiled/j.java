/*
 * Decompiled with CFR 0.152.
 * 
 * Could not load the following classes:
 *  javax.microedition.lcdui.Graphics
 */
import java.util.Vector;
import javax.microedition.lcdui.Graphics;

public final class j
extends u {
    public String e;
    public final short[] f;
    private m l;
    private int m;
    private int n;
    private Vector o;
    private Vector p;
    private Vector q;
    private Vector r;
    private y s;
    private short[] t;
    private l u;
    private boolean v;
    private boolean w;
    private boolean x;
    public m g;
    public m h;
    private String y;
    private int z;
    public boolean i;
    public int j;
    public int k;
    private String A;
    private int[][] B;
    private int C;
    private short[] D;
    private short[] E;
    private short[] F;

    public j(ad ad2) {
        super(ad2);
        short[] sArray = new short[6];
        sArray[1] = 1;
        sArray[2] = 2;
        sArray[3] = 3;
        sArray[4] = 4;
        sArray[5] = 5;
        this.f = sArray;
        this.l = new m(10);
        this.o = new Vector();
        this.p = new Vector();
        this.q = new Vector();
        this.r = new Vector();
        short[][] sArrayArray = new short[4][];
        short[] sArray2 = new short[7];
        sArray2[0] = 34;
        sArray2[1] = 4;
        sArray2[3] = 1;
        sArray2[4] = 1;
        sArray2[5] = 4;
        sArray2[6] = 140;
        sArrayArray[0] = sArray2;
        short[] sArray3 = new short[7];
        sArray3[0] = 127;
        sArray3[1] = 4;
        sArray3[3] = 1;
        sArray3[5] = 45;
        sArray3[6] = 140;
        sArrayArray[1] = sArray3;
        short[] sArray4 = new short[7];
        sArray4[0] = 127;
        sArray4[1] = 4;
        sArray4[3] = 1;
        sArray4[5] = 45;
        sArray4[6] = 140;
        sArrayArray[2] = sArray4;
        short[] sArray5 = new short[7];
        sArray5[0] = 127;
        sArray5[1] = 4;
        sArray5[3] = 1;
        sArray5[5] = 45;
        sArray5[6] = 140;
        sArrayArray[3] = sArray5;
        this.s = new y(new Vector[]{this.o, this.p, this.q, this.r}, sArrayArray);
        this.t = new short[]{88, 139, 58, 139, 117, 139, 44, 139, 88, 139, 132, 139};
        this.g = new m(30);
        this.h = new m(20);
        this.D = new short[]{2, 46, 89, 133};
        this.E = new short[]{2, 27, 46, 52, 56, 62};
        short[] sArray6 = new short[3];
        sArray6[1] = 15;
        sArray6[2] = 18;
        this.F = sArray6;
        ac.a(this.o, new String[]{"\u653b\u51fb", "\u9b54\u6cd5", "\u7269\u54c1", "\u9003\u8dd1"}, null, new int[]{3, 1, 2, -1});
        this.s.i = 2;
    }

    public final void a(boolean bl) {
        if (bl) {
            this.A = ab.a().a;
            ab.a().b();
        }
        int n2 = 0;
        while (n2 < this.l.a) {
            l l2 = (l)this.l.a(n2);
            if (l2.l) {
                if (bl) {
                    a.a("/fighter.bin", l2.a);
                } else {
                    a.b(l2.a);
                }
            }
            ++n2;
        }
        if (bl) {
            a.a("/effect.bin", this.e);
        } else {
            a.b(this.e);
        }
        if (bl) {
            ++this.a.a;
            n2 = 0;
            int n3 = 0;
            while (n2 < this.l.a) {
                l l3 = (l)this.l.a(n2);
                if (l3.l) {
                    int n4 = this.n * this.n - this.n + 2 * n3++;
                    l3.b(this.t[n4], this.t[n4 + 1]);
                    this.h.a(String.valueOf(l3.c) + "\u51fa\u73b0\u4e86");
                }
                l3.a(true);
                l3.a(8, 4, j.b(l3), true);
                ++n2;
            }
            this.h.a("\u8fdb\u5165\u6218\u6597");
            this.B = new int[4][4];
            this.d();
        } else {
            this.l.b();
            this.n = 0;
            this.m = 0;
            this.w = false;
            this.x = false;
        }
        if (bl) {
            if (this.a.k == 1) {
                ab.a().a("2.mid", -1);
                return;
            }
            ab.a().a("1.mid", -1);
            return;
        }
        if (this.A != null) {
            ab.a().a(this.A, -1);
            return;
        }
        ab.a().b();
    }

    private static int b(l l2) {
        int n2 = l2.a(8, 3);
        if (l2.e[40] != 0) {
            n2 += l2.f[40];
        }
        return n2;
    }

    public final void a(l l2) {
        l2.r = true;
        l2.n = this.l.a;
        if (l2.l) {
            ++this.n;
        } else {
            ++this.m;
        }
        l2.r = true;
        l2.s = false;
        this.l.a(l2);
    }

    private void a(Vector vector, boolean bl, boolean bl2) {
        vector.removeAllElements();
        int n2 = 0;
        while (n2 < this.l.a) {
            l l2 = (l)this.l.a(n2);
            if (l2.l == bl && l2.o == bl2 && !l2.s) {
                l2.y = 0;
                vector.addElement(l2);
            }
            ++n2;
        }
    }

    private int b(boolean bl) {
        int n2 = ac.a(this.m);
        int n3 = 0;
        while (n3 < this.l.a) {
            l l2 = (l)this.l.a(n3);
            if (l2.l == bl && !l2.o && n2-- <= 0) {
                return l2.n;
            }
            ++n3;
        }
        return -1;
    }

    /*
     * Unable to fully structure code
     */
    private void b() {
        block18: {
            block19: {
                block17: {
                    if (this.w || this.m > 0 || this.a.m == 0) {
                        this.a.a(new String[]{"stage", String.valueOf(4), "0"}, true);
                    }
                    if (!this.w && this.m == 0) {
                        this.a.a(new String[]{"stage", String.valueOf(0), String.valueOf(2)}, true);
                    }
                    if (!this.w) break block17;
                    this.a.l = 0;
                    v0 = this.h;
                    v1 = "\u9003\u79bb\u6218\u6597";
                    break block18;
                }
                if (this.m <= 0) break block19;
                this.a.l = 1;
                this.h.a("\u654c\u4eba\u5168\u706d\uff0c\u6218\u6597\u80dc\u5229");
                ab.a().a("3.mid", 1);
                var1_1 = 0;
                var2_2 = 0;
                var3_3 = new f(17);
                var4_4 = 0;
                while (var4_4 < this.l.a) {
                    var5_5 = (l)this.l.a(var4_4);
                    if (var5_5.l && !var5_5.s) {
                        var1_1 += var5_5.a(1, 0);
                        var2_2 += var5_5.a(11, 0);
                        var6_6 = 0;
                        while (var5_5.h != null && var6_6 < var5_5.h.length) {
                            if (ac.a(100) < var5_5.h[var6_6 + 1]) {
                                var3_3.a(var5_5.h[var6_6]);
                            }
                            var6_6 += 2;
                        }
                    }
                    ++var4_4;
                }
                this.h.a("\u83b7\u5f97\u7ecf\u9a8c\u503c \\b" + var1_1 + "\\c \u70b9");
                var4_4 = 0;
                while (var4_4 < this.l.a) {
                    block20: {
                        var5_5 = (l)this.l.a(var4_4);
                        if (var5_5.l) break block20;
                        var5_5.a(1, 4, var1_1, false);
                        if (var5_5.a(1, 4) < var5_5.a(1, 0) || var5_5.a(0, 0) >= 28) break block20;
                        var5_5.a(0, 0, 1, false);
                        var5_5.a(1, 4, var5_5.a(1, 4) - var5_5.a(1, 0), true);
                        var5_5.a(1, 0, ac.c(var5_5.a(0, 0)), true);
                        switch (var5_5.m) {
                            case 1: {
                                var5_5.a(2, 0, (var5_5.a(2, 0) + 3) * 11 / 10, true);
                                v2 = var5_5;
                                v3 = 4;
                                v4 = 0;
                                v5 = var5_5.a(2, 0);
                                v6 = 3;
                                ** GOTO lbl81
                            }
                            case 2: {
                                var5_5.a(2, 0, (var5_5.a(2, 0) + 3) * 108 / 100, true);
                                var5_5.a(4, 0, var5_5.a(2, 0) * 110 / 100 + 2, true);
                                var5_5.a(6, 0, (var5_5.a(6, 0) + 2) * 104 / 100, true);
                                var5_5.a(7, 0, var5_5.a(6, 0) * 65 / 100 + 3, true);
                                v7 = var5_5;
                                v8 = 8;
                                v9 = 0;
                                v10 = var5_5.a(6, 0);
                                v11 = 90;
                                ** GOTO lbl89
                            }
                            case 3: {
                                var5_5.a(2, 0, (var5_5.a(2, 0) + 3) * 11 / 10, true);
                                var5_5.a(6, 0, (var5_5.a(6, 0) + 3) * 104 / 100, true);
                                var5_5.a(7, 0, var5_5.a(6, 0) * 6 / 10 + 3, true);
                                v7 = var5_5;
                                v8 = 8;
                                v9 = 0;
                                v10 = var5_5.a(6, 0);
                                v11 = 40;
                                ** GOTO lbl89
                            }
                            case 4: {
                                var5_5.a(2, 0, (var5_5.a(2, 0) + 3) * 11 / 10, true);
                                v2 = var5_5;
                                v3 = 4;
                                v4 = 0;
                                v5 = var5_5.a(2, 0);
                                v6 = 5;
lbl81:
                                // 2 sources

                                v2.a(v3, v4, v5 * v6 / 10 + 2, true);
                                var5_5.a(6, 0, (var5_5.a(6, 0) + 3) * 104 / 100, true);
                                var5_5.a(7, 0, var5_5.a(6, 0) * 6 / 10 + 3, true);
                                v7 = var5_5;
                                v8 = 8;
                                v9 = 0;
                                v10 = var5_5.a(6, 0);
                                v11 = 55;
lbl89:
                                // 3 sources

                                v7.a(v8, v9, v10 * v11 / 100 + 1, true);
                            }
                        }
                        var6_8 = 2;
                        while (var6_8 < var5_5.d.length) {
                            v12 = (short[])var5_5.d[var6_8];
                            var7_11 = v12;
                            v12[3] = (short)((var7_11[0] + var7_11[1]) * var7_11[2] / 100);
                            ++var6_8;
                        }
                        var5_5.a(3, 0, var5_5.a(2, 3), true);
                        var5_5.a(5, 0, var5_5.a(4, 3), true);
                        var5_5.o = false;
                        this.h.a(String.valueOf(var5_5.c) + " \u5347\u7ea7\u4e86");
                        var6_9 = t.d[var5_5.m];
                        var7_10 = 0;
                        var8_12 = var5_5.a(0, 0);
                        while (var7_10 < var6_9.length) {
                            if (var6_9[var7_10] == var8_12) {
                                var9_13 = a.d(var6_9[var7_10 + 1]);
                                this.a.a(var5_5.b, var9_13.a);
                                this.h.a(String.valueOf(var5_5.c) + " \u5b66\u4f1a \\b" + var9_13.c);
                            }
                            var7_10 += 2;
                        }
                    }
                    ++var4_4;
                }
                this.a.i += var2_2;
                this.h.a("\u83b7\u5f97\u94f6\u5e01 \\b" + var2_2 + "\\c \u679a");
                var4_4 = 0;
                while (var4_4 < var3_3.a) {
                    var5_5 = a.d(var3_3.b(var4_4));
                    a.a(var5_5.a, 1);
                    this.h.a("\u83b7\u5f97\u7269\u54c1 \\b" + var5_5.c);
                    ++var4_4;
                }
                this.d();
                return;
            }
            this.a.l = 0;
            v0 = this.h;
            v1 = "\u961f\u4f0d\u5168\u706d\uff0c\u6218\u6597\u5931\u8d25";
        }
        v0.a(v1);
    }

    private int c(l l2) {
        int n2 = 0;
        while (n2 < this.a.d.size()) {
            if (this.a.d.elementAt(n2) == l2) {
                return n2;
            }
            ++n2;
        }
        return -1;
    }

    private void c() {
        if (this.a.n.a()) {
            int n2;
            int n3 = this.s.b();
            int n4 = this.s.a;
            int n5 = this.s.a(n4);
            int n6 = this.s.b(n4);
            Object object = this.s.c(n4);
            l l2 = this.u;
            block0 : switch (n5) {
                case 0: {
                    if (n3 != 2) break;
                    switch (n6) {
                        case 0: {
                            this.a(this.r, true, false);
                            break;
                        }
                        case 1: {
                            if (this.u.g.length < 1) {
                                this.s.b = 1;
                                break;
                            }
                            a.a(this.u.g, this.p, 3);
                            int n7 = 0;
                            while (n7 < this.p.size()) {
                                if (((z)this.p.elementAt((int)n7)).g[2] > this.u.a(5, 0)) {
                                    this.p.removeElementAt(n7--);
                                }
                                ++n7;
                            }
                            break block0;
                        }
                        case 2: {
                            a.b(this.f, this.q, 3);
                            break;
                        }
                        case 3: {
                            if (this.a.k != 1) break;
                            this.u = null;
                            if (ac.a(100) < 50) {
                                this.w = true;
                                this.m = 0;
                                break;
                            }
                            this.g.a("\u9003\u8dd1\u5931\u8d25");
                        }
                    }
                    break;
                }
                case 1: 
                case 2: {
                    if (n3 != 2) break;
                    z z2 = (z)object;
                    n2 = n5 == 1 ? z2.b - 20 : z2.b;
                    this.a(this.r, n2 > 3, n2 == 2 || n2 == 3);
                    this.s.a(this.s.a + 1, z2.b % 2 > 0);
                    break;
                }
                case 3: {
                    switch (n3) {
                        case 2: {
                            int n8 = this.s.b(0);
                            if (n8 == 0) {
                                this.u.a(1, this.l, ((l)object).n, false, 0);
                            }
                            if (n8 > 0) {
                                z z3 = (z)this.s.c(n4 - 1);
                                int n9 = n8 == 1 ? z3.b - 20 : z3.b;
                                int n10 = ((l)object).n;
                                if (n9 % 2 == 1) {
                                    n10 = n9 > 1 ? -2 : -1;
                                }
                                this.u.a(n8 + 1, this.l, n10, n9 == 2 || n9 == 3, z3.a);
                            }
                            this.u = null;
                        }
                    }
                }
            }
            if (n3 > 0) {
                int n11 = this.c(l2);
                if (n3 == 2) {
                    int n12;
                    int n13;
                    y y2;
                    n2 = object instanceof z ? ((z)object).j : ((l)object).y;
                    if (n2 < 0) {
                        n2 = 0;
                    }
                    if (this.B[n11][n5] != n6) {
                        this.B[n11][n5] = n6;
                        y2 = this.s;
                        n13 = n2;
                        n12 = 0;
                    } else {
                        y2 = this.s;
                        n13 = n2;
                        n12 = this.B[n11][n2];
                    }
                    y2.a(n13, n12);
                }
                if (n3 == 3) {
                    this.B[n11][n5] = n6;
                }
            }
        }
    }

    private void d(l l2) {
        if (this.a.k == 1 && ac.a(100) < 7) {
            l2.s = true;
            this.g.a(String.valueOf(l2.c) + "\u9003\u8d70\u4e86");
        } else {
            short s2 = l2.g[l2.j];
            int n2 = s2 == 0 ? 1 : 2;
            int n3 = this.b(false);
            if (n2 == 2) {
                z z2 = a.d(s2);
                if (z2.g[2] <= l2.a(5, 0)) {
                    n3 = z2.b < 22 ? (z2.b % 2 == 0 ? this.b(true) : -1) : (z2.b % 2 == 0 ? this.b(false) : -2);
                } else {
                    n2 = 1;
                }
            }
            ++l2.j;
            l2.j %= l2.g.length;
            l2.a(n2, this.l, n3, false, s2);
        }
        this.v = true;
    }

    public final void a() {
        if (this.g.a > 0 && this.z == 0) {
            this.z = 11;
            this.y = (String)this.g.a();
        }
        if (this.z > 0) {
            if (--this.z == 0) {
                this.y = null;
            }
            return;
        }
        if (this.h.a > 0) {
            if (n.a(4)) {
                n.b();
                int n2 = 0;
                while (n2 < 4) {
                    this.h.a();
                    ++n2;
                }
            }
            return;
        }
        if (this.x && this.h.a == 0) {
            --this.a.a;
            return;
        }
        if (this.u == null && !this.v) {
            int n3 = 0;
            while (n3 < this.l.a) {
                l l2 = (l)this.l.a(n3);
                if (l2.r && (l2.o || l2.s)) {
                    l2.r = false;
                    if (l2.l) {
                        l2.p = false;
                        --this.n;
                    } else {
                        --this.m;
                    }
                }
                if (!(l2.o || l2.r || l2.s)) {
                    l2.r = true;
                    if (l2.l) {
                        l2.p = true;
                        ++this.n;
                    } else {
                        ++this.m;
                    }
                }
                ++n3;
            }
            if (this.m > 0 && this.n > 0) {
                l l3;
                block2: while (true) {
                    l l4;
                    l3 = (l)this.l.a(0);
                    int n4 = 1;
                    while (n4 < this.l.a) {
                        l4 = (l)this.l.a(n4);
                        if (!l4.o && !l4.s && (l4.a(8, 4) > l3.a(8, 4) || l3.o || l3.s)) {
                            l3 = l4;
                        }
                        ++n4;
                    }
                    if (l3.a(8, 4) != 0) break;
                    n4 = 0;
                    while (true) {
                        if (n4 >= this.l.a) continue block2;
                        l4 = (l)this.l.a(n4);
                        l4.a(8, 4, j.b(l4), true);
                        l4.a(false);
                        ++n4;
                    }
                    break;
                }
                l3.a(8, 4, 0, true);
                if (l3.l) {
                    this.d(l3);
                } else {
                    this.u = l3;
                    this.s.a();
                    this.s.a(0, this.B[this.c(this.u)][0]);
                }
                this.C = 0;
                return;
            }
            if (!this.x) {
                this.x = true;
                this.b();
                return;
            }
        } else {
            l l5;
            if (this.u != null) {
                this.c();
            }
            int n5 = 0;
            while (n5 < this.l.a) {
                l5 = (l)this.l.a(n5);
                if (l5 != this.u) {
                    l5.a(this);
                }
                ++n5;
            }
            this.v = false;
            n5 = 0;
            while (n5 < this.l.a) {
                l5 = (l)this.l.a(n5);
                if (l5.a()) {
                    this.v = true;
                }
                ++n5;
            }
        }
    }

    private void d() {
        Graphics graphics = ac.b[0];
        graphics.setClip(0, 0, 176, 220);
        graphics.setColor(0);
        graphics.fillRect(0, 0, 176, 208);
        graphics.setColor(524444);
        graphics.fillRect(0, 0, 176, 74);
        graphics.setColor(393342);
        graphics.fillRect(0, 74, 176, 10);
        graphics.setColor(327775);
        graphics.fillRect(0, 84, 176, 10);
        graphics.setColor(196674);
        graphics.fillRect(0, 94, 176, 10);
        graphics.setColor(131106);
        graphics.fillRect(0, 104, 176, 10);
        ac.a(graphics, 2, 2, 172, 65, 0);
        int n2 = 0;
        while (n2 < this.a.d.size()) {
            l l2 = (l)this.a.d.elementAt(n2);
            int n3 = this.D[n2];
            a.a(l2.a).a(graphics, n3, this.E[0]);
            graphics.setColor(0xB00000);
            graphics.fillRect(n3 += 2, (int)this.E[3], 37, 3);
            graphics.setColor(0xBDBDBD);
            graphics.fillRect(n3, (int)this.E[5], 37, 3);
            a.a("smallnum").a(graphics, 10, n3 + this.F[1], this.E[2]);
            ac.a(graphics, "smallnum", n3 + this.F[2], this.E[2], l2.a(2, 3), false, 0);
            a.a("smallnum").a(graphics, 10, n3 + this.F[1], this.E[4]);
            ac.a(graphics, "smallnum", n3 + this.F[2], this.E[4], l2.a(4, 3), false, 0);
            ++n2;
        }
        a.a(this.e).a(graphics, 0, 180);
    }

    public final void a(Graphics graphics) {
        l l2;
        graphics.setClip(0, 0, 176, 220);
        graphics.setColor(0);
        graphics.fillRect(0, 0, 176, 220);
        graphics.drawImage(ac.a[0], this.j, this.k, 0);
        int n2 = 0;
        while (n2 < this.a.d.size()) {
            int n3;
            Graphics graphics2;
            l2 = (l)this.a.d.elementAt(n2);
            int n4 = this.D[n2] + this.j;
            if (l2 == this.u) {
                graphics.setColor(0xFFFC00);
                graphics.drawRect(n4 - 1, this.k + 1, 42, 66);
                ac.a(graphics, n4 - 2, this.k, 44, 68);
            }
            n4 += 2;
            int n5 = l2.a(3, 0) * 37 / l2.a(2, 3);
            if (n5 < 1 && l2.a(3, 0) != 0) {
                n5 = 1;
            }
            graphics.setColor(0xDEDE00);
            graphics.fillRect(n4, this.k + this.E[3], n5, 3);
            int n6 = l2.a(4, 3) == 0 ? 0 : l2.a(5, 0) * 37 / l2.a(4, 3);
            if (n6 < 1 && l2.a(5, 0) != 0) {
                n6 = 1;
            }
            graphics.setColor(0x525FFF);
            graphics.fillRect(n4, this.k + this.E[5], n6, 3);
            if (n5 == 0) {
                graphics2 = graphics;
                n3 = 0xBDBDBD;
            } else if (n5 * 100 / 37 < 30) {
                graphics2 = graphics;
                n3 = 0xB00000;
            } else {
                graphics2 = graphics;
                n3 = 16767757;
            }
            graphics2.setColor(n3);
            graphics.drawString(l2.c, n4, this.k + this.E[1] - 2 + 2, 0);
            ac.a(graphics, "smallnum", n4, this.k + this.E[2], l2.a(3, 0), false, 0);
            ac.a(graphics, "smallnum", n4, this.k + this.E[4], l2.a(5, 0), false, 0);
            graphics.setClip(0, 0, 176, 220);
            ++n2;
        }
        n2 = 0;
        while (n2 < this.l.a) {
            l2 = (l)this.l.a(n2);
            if (l2.l) {
                l2.a(graphics);
            }
            ++n2;
        }
        graphics.setClip(0, 0, 176, 220);
        if (this.y != null) {
            ac.a(graphics, 4, 158, 168, 18, 2);
            graphics.setColor(0xFFFFFF);
            graphics.drawString(this.y, (176 - ac.a(this.y)) / 2, 157, 0);
        }
        if (this.h.a > 0) {
            ac.a(graphics, 4, 140, 168, 76, 2);
            graphics.setColor(0xFFFFFF);
            int n7 = 0;
            while (n7 < 4 && n7 < this.h.a) {
                ac.a(graphics, (String)this.h.a(n7), 4, 141 + n7 * 19, 168);
                ++n7;
            }
            a.a("varrow").a(graphics, 164, 208 + this.C % 4);
        }
        if (this.u != null) {
            this.s.a(this, graphics);
        }
        if (this.i) {
            graphics.setColor(0xFFFFFF);
            graphics.setClip(0, 0, 176, 220);
            graphics.fillRect(0, 0, 176, 220);
        }
        ++this.C;
    }

    public final boolean a(Graphics graphics, int n2, Object object, int n3, int n4, int n5) {
        z z2;
        int n6 = this.s.a(n2);
        int n7 = this.s.c - this.s.h - 6;
        if (n6 == 1) {
            z2 = (z)object;
            ac.a(graphics, n4 + n7, n5, (int)z2.g[2], 2, false);
        }
        if (n6 == 2) {
            z2 = (z)object;
            int n8 = z2.h > 99 ? 99 : (int)z2.h;
            ac.a(graphics, n4 + n7, n5, n8, 2, false);
            graphics.drawString("\u00d7", n4 + n7 - 16 - 16 + 4, n5, 0);
        }
        return false;
    }

    public final boolean a(int n2) {
        return n2 <= 0 || this.s.a == n2;
    }
}

