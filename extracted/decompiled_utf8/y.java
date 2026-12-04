/*
 * Decompiled with CFR 0.152.
 * 
 * Could not load the following classes:
 *  javax.microedition.lcdui.Graphics
 */
import java.util.Vector;
import javax.microedition.lcdui.Graphics;

public final class y {
    private Vector[] j;
    private short[][] k;
    private int[] l;
    private int[] m = new int[20];
    private boolean[] n = new boolean[20];
    public int a;
    private int o;
    private int p;
    public int b;
    private int q;
    private int r;
    private int s;
    private int t;
    private int u;
    private int v;
    public int c;
    public int d;
    public int e;
    public int f;
    public int g;
    public int h;
    public int i = 4;

    public y(Vector[] vectorArray, short[][] sArray) {
        this.j = vectorArray;
        this.k = sArray;
        this.l = new int[vectorArray.length];
        this.a();
    }

    private int d(int n2) {
        if (this.k[n2][3] == 0) {
            return 0;
        }
        return this.l[n2];
    }

    public final void a() {
        this.o = 0;
        this.a = 0;
        this.m[1] = 0;
        this.m[0] = 0;
        this.q = 0;
        this.b = 0;
        this.p = this.d(this.o);
        this.d();
    }

    public final int a(int n2) {
        return this.m[n2 * 4];
    }

    public final int b(int n2) {
        return this.m[n2 * 4 + 1];
    }

    public final Object c(int n2) {
        Vector vector = this.j[this.m[n2 * 4]];
        if (vector.size() > 0) {
            return vector.elementAt(this.m[n2 * 4 + 1]);
        }
        return null;
    }

    public final void a(int n2, int n3) {
        int n4 = 0;
        while (n4 <= this.a) {
            if (n2 == this.m[n4 * 4]) {
                this.m[n4 * 4 + 1] = n3;
            }
            ++n4;
        }
        this.l[n2] = n3;
        if (this.o == n2) {
            this.p = n3;
        }
    }

    public final void a(int n2, boolean bl) {
        this.n[n2] = bl;
    }

    private void c() {
        if (this.q > 0 && this.r >= 0) {
            this.m[this.a * 4 + 2] = this.s;
            this.m[this.a * 4 + 3] = this.t;
            ++this.a;
            this.o = this.r;
            this.p = this.d(this.o);
            this.m[this.a * 4] = this.o;
            this.m[this.a * 4 + 1] = this.p;
            this.d();
        }
        if (this.q < 0) {
            this.a(this.a, false);
            --this.a;
            this.o = this.m[this.a * 4];
            this.p = this.m[this.a * 4 + 1];
            this.s = this.m[this.a * 4 + 2];
            this.t = this.m[this.a * 4 + 3];
        }
        this.q = 0;
    }

    private void e(int n2) {
        this.p = (this.p + n2 + this.j[this.o].size()) % this.j[this.o].size();
        this.d();
    }

    private void d() {
        int n2;
        y y2;
        int n3 = this.j[this.o].size();
        if (this.p < 0) {
            this.p = 0;
        }
        if (this.p >= n3) {
            this.p = 0;
        }
        if (this.s <= 0) {
            this.s = 0;
            y2 = this;
            n2 = this.k[this.o][1];
        }
        while (this.s > 0 && n3 < this.t) {
            --this.s;
            y2 = this;
            n2 = y2.t = this.s + this.k[this.o][1];
        }
        if (this.p < this.s) {
            this.s = this.p;
            this.t = this.s + this.k[this.o][1];
        }
        if (this.p >= this.t) {
            this.t = this.p + 1;
            this.s = this.t - this.k[this.o][1];
        }
    }

    public final int b() {
        while (this.q != 0 || this.b > 0) {
            this.c();
            if (this.b <= 0) continue;
            this.q = -1;
            --this.b;
        }
        this.d();
        this.m[this.a * 4 + 1] = this.p;
        if (this.j[this.o].size() > 0) {
            if (n.a(0)) {
                ++this.u;
                this.u %= 3;
                if (this.u == 1) {
                    this.e(-1);
                    return 1;
                }
            } else {
                this.u = 0;
            }
            if (n.a(2)) {
                ++this.v;
                this.v %= 3;
                if (this.v == 1) {
                    this.e(1);
                    return 1;
                }
            } else {
                this.v = 0;
            }
            if (n.a(4)) {
                n.b();
                this.q = 1;
                Object e2 = this.j[this.o].elementAt(this.p);
                this.r = e2 instanceof z ? ((z)e2).j : ((l)e2).y;
                this.l[this.o] = this.p;
                return 2;
            }
        }
        if (n.a(5)) {
            n.b();
            if (this.a > 0) {
                this.q = -1;
            }
            this.l[this.o] = this.p;
            return 3;
        }
        return 0;
    }

    public final void a(u u2, Graphics graphics) {
        int n2 = 0;
        while (n2 <= this.a) {
            if (u2.a(n2)) {
                int n3 = this.m[n2 * 4];
                int n4 = n2 == this.a ? this.p : this.m[n2 * 4 + 1];
                int n5 = n2 == this.a ? this.s : this.m[n2 * 4 + 2];
                int n6 = n2 == this.a ? this.t : this.m[n2 * 4 + 3];
                Vector vector = this.j[n3];
                this.c = this.k[n3][0];
                this.d = this.k[n3][1] * 19;
                this.g = this.k[n3][2];
                if (this.g != 0) {
                    this.d += this.g * 18 + 8;
                }
                this.e = this.k[n3][5];
                this.f = this.k[n3][6];
                if (this.e == -1) {
                    this.e = (176 - this.c) / 2;
                }
                if (this.f == -1) {
                    this.f = (220 - this.d) / 2;
                }
                Object var9_9 = null;
                if (!u2.a(graphics, n2)) {
                    int n7;
                    int n8;
                    int n9;
                    int n10;
                    ac.a(graphics, this.e, this.f, this.c, this.d, this.i);
                    int n11 = this.h = vector.size() > this.k[n3][1] ? 6 : 0;
                    if (this.h > 0) {
                        n10 = this.e + this.c - 3;
                        n9 = this.k[n3][1] * 19;
                        graphics.setColor(0x666666);
                        graphics.fillRect(n10, this.f, 3, n9);
                        graphics.setColor(0xAAAAAA);
                        n8 = n5 * n9 / vector.size();
                        n7 = this.k[n3][1] * n9 / vector.size();
                        if (Math.abs(n8 + n7 - n9) < 2) {
                            n7 = n9 - n8;
                        }
                        graphics.fillRect(n10, this.f + n8, 3, n7);
                    }
                    n10 = n5;
                    n9 = 0;
                    while (n10 < vector.size() && n10 < n6) {
                        n8 = n9 * 19;
                        n7 = this.e + 3;
                        int n12 = this.f + n8 + 2 - 2;
                        Object e2 = vector.elementAt(n10);
                        if (n4 == n10 || this.n[n2]) {
                            graphics.setColor(12432128);
                            graphics.fillRect(this.e, this.f + n8, this.k[n3][0] - this.h, 19);
                            var9_9 = e2;
                        }
                        graphics.setColor(0xFFFFFF);
                        if (!u2.a(graphics, n2, e2, n10, n7, n12)) {
                            int n13;
                            int n14;
                            String string;
                            Graphics graphics2;
                            String string2 = e2 instanceof z ? ((z)e2).c : ((l)e2).c;
                            short[] sArray = e2 instanceof z ? ((z)e2).g : null;
                            int n15 = 0;
                            if (sArray != null) {
                                a.a("icon").a(graphics, sArray[0], n7 - 1, n12 + 2 - 2);
                                graphics.setClip(0, 0, 176, 220);
                                n15 = 12;
                            }
                            if (this.k[n3][4] == 0) {
                                graphics2 = graphics;
                                string = string2;
                                n14 = n7;
                                n13 = n15;
                            } else {
                                int n16 = (this.c - ac.a(string2)) / 2;
                                graphics2 = graphics;
                                string = string2;
                                n14 = this.e + n16;
                                n13 = 1;
                            }
                            graphics2.drawString(string, n14 + n13, n12, 0);
                        }
                        ++n10;
                        ++n9;
                    }
                    if (var9_9 != null && this.g > 0) {
                        n10 = this.f + this.k[n3][1] * 19 + this.i;
                        graphics.setColor(0xB2B2B2);
                        graphics.drawLine(this.e - this.i, n10 + 1, this.e + this.c + this.i, n10 + 1);
                        String string = var9_9 instanceof z ? ((z)var9_9).d : null;
                        if (string != null) {
                            graphics.setColor(0xFFFFFF);
                            ac.a(graphics, string, this.e, n10 + this.i + 2, this.c);
                        }
                    }
                }
            }
            ++n2;
        }
    }
}

