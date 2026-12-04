/*
 * Decompiled with CFR 0.152.
 * 
 * Could not load the following classes:
 *  javax.microedition.lcdui.Graphics
 */
import java.util.Vector;
import javax.microedition.lcdui.Graphics;

public final class ag
extends u {
    private Vector e = new Vector();
    private Vector f = new Vector();
    private Vector g = new Vector();
    private Vector h = new Vector();
    private Vector i = new Vector();
    private Vector j = new Vector();
    private Vector k = new Vector();
    private int l;
    private int m;
    private int n;
    private y o;
    private short[][] p;
    private String[] q;
    private short[][] r;
    private z s;
    private z t;
    private String[] u;
    private int v;

    public ag(ad ad2) {
        super(ad2);
        short[][] sArrayArray = new short[7][];
        short[] sArray = new short[7];
        sArray[0] = 80;
        sArray[1] = 6;
        sArray[3] = 1;
        sArray[4] = 1;
        sArray[5] = -1;
        sArray[6] = -1;
        sArrayArray[0] = sArray;
        short[] sArray2 = new short[7];
        sArray2[0] = 168;
        sArray2[1] = 5;
        sArray2[3] = 1;
        sArray2[5] = -1;
        sArray2[6] = -1;
        sArrayArray[1] = sArray2;
        short[] sArray3 = new short[7];
        sArray3[0] = 168;
        sArray3[1] = 6;
        sArray3[2] = 2;
        sArray3[3] = 1;
        sArray3[5] = -1;
        sArray3[6] = -1;
        sArrayArray[2] = sArray3;
        short[] sArray4 = new short[7];
        sArray4[0] = 168;
        sArray4[1] = 4;
        sArray4[2] = 2;
        sArray4[3] = 1;
        sArray4[5] = -1;
        sArray4[6] = -1;
        sArrayArray[3] = sArray4;
        short[] sArray5 = new short[7];
        sArray5[0] = 54;
        sArray5[1] = 3;
        sArray5[3] = 1;
        sArray5[4] = 1;
        sArray5[5] = -1;
        sArray5[6] = -1;
        sArrayArray[4] = sArray5;
        short[] sArray6 = new short[7];
        sArray6[0] = 146;
        sArray6[1] = 4;
        sArray6[2] = 2;
        sArray6[5] = -1;
        sArray6[6] = -1;
        sArrayArray[5] = sArray6;
        short[] sArray7 = new short[7];
        sArray7[0] = 44;
        sArray7[1] = 4;
        sArray7[4] = 1;
        sArray7[5] = -1;
        sArray7[6] = -1;
        sArrayArray[6] = sArray7;
        this.o = new y(new Vector[]{this.e, this.f, this.g, this.h, this.i, this.j, this.k}, sArrayArray);
        short[][] sArrayArray2 = new short[3][];
        short[] sArray8 = new short[4];
        sArray8[1] = 1;
        sArray8[2] = 2;
        sArray8[3] = 3;
        sArrayArray2[0] = sArray8;
        sArrayArray2[1] = new short[]{10, 11, 12, 13, 14};
        sArrayArray2[2] = new short[]{30};
        this.p = sArrayArray2;
        this.q = new String[]{"\u4f7f\u7528\u7c7b", "\u88c5\u5907\u7c7b", "\u7279\u6b8a\u7c7b"};
        this.r = new short[][]{{10}, {11}, {12}, {13}, {14}};
        this.s = new z(0, 0, "\u65e0", "", 0, null, null);
        this.t = new z(0, 0, "\u5378\u4e0b\u5f53\u524d\u88c5\u5907", "", 0, null, null);
        this.u = new String[]{"\u6b66\u5668", "\u5934\u90e8", "\u8eab\u4f53", "\u624b\u90e8", "\u9970\u54c1"};
        ac.a(this.e, new String[]{"\u5c5e\u6027\u88c5\u5907", "\u7269\u54c1\u9053\u5177", "\u9b54\u6cd5\u6280\u80fd", "\u4fdd\u5b58\u8fdb\u5ea6", "\u8bfb\u53d6\u8fdb\u5ea6", "\u9000\u51fa\u6e38\u620f"}, null, new int[]{1, 2, 3, 4, 4, -1});
        ac.a(this.i, new String[]{"\u8bb0\u5f55\u4e00", "\u8bb0\u5f55\u4e8c", "\u8bb0\u5f55\u4e09"}, null, null);
        this.o.i = 2;
        this.d = false;
    }

    public final void a(boolean bl) {
        if (bl) {
            this.o.a();
            this.v = 0;
        }
    }

    private void a(l l2) {
        this.f.removeAllElements();
        int n2 = 0;
        while (n2 < l2.i.length) {
            z z2 = this.s;
            if (l2.i[n2] > 0) {
                z2 = a.d(l2.i[n2]);
            }
            z2.j = (byte)5;
            this.f.addElement(z2);
            ++n2;
        }
    }

    private void b(int n2) {
        a.b(this.p[n2], this.g, 6);
        int n3 = 0;
        while (n3 < this.g.size()) {
            z z2 = (z)this.g.elementAt(n3);
            if (z2.h == z2.i) {
                this.g.removeElementAt(n3--);
            } else if (z2.b > 4) {
                z2.j = (byte)-1;
            }
            ++n3;
        }
    }

    private void b(l l2) {
        a.a(l2.g, this.h, 6);
        int n2 = 0;
        while (n2 < this.h.size()) {
            z z2 = (z)this.h.elementAt(n2);
            if (z2.g[2] > l2.a(5, 0)) {
                this.h.removeElementAt(n2--);
            } else if (z2.b > 23) {
                z2.j = (byte)-1;
            }
            ++n2;
        }
    }

    private void a(l l2, int n2) {
        a.b(this.r[n2], this.j, -1);
        int n3 = 0;
        while (n3 < this.j.size()) {
            z z2 = (z)this.j.elementAt(n3);
            short s2 = z2.g[1];
            if (s2 != 0 && s2 != l2.m || z2.h == z2.i) {
                this.j.removeElementAt(n3--);
            }
            ++n3;
        }
        this.j.insertElementAt(this.t, 0);
    }

    private void c(int n2) {
        this.k.removeAllElements();
        int n3 = 0;
        while (n3 < this.a.d.size()) {
            l l2 = (l)this.a.d.elementAt(n3);
            if (n2 == 0 || n2 == 1 && !l2.o || n2 == 2 && l2.o) {
                l2.y = -1;
                this.k.addElement(l2);
            }
            ++n3;
        }
    }

    public final void a() {
        if (this.a.n.a()) {
            int n2 = this.o.b();
            int n3 = this.o.a(this.o.a);
            int n4 = this.o.b(this.o.a);
            Object object = this.o.c(this.o.a);
            switch (n3) {
                case 0: {
                    if (n2 == 2) {
                        switch (n4) {
                            case 0: {
                                this.a((l)this.a.d.elementAt(this.l));
                                break;
                            }
                            case 1: {
                                this.b(this.m);
                                break;
                            }
                            case 2: {
                                this.b((l)this.a.d.elementAt(this.n));
                                break;
                            }
                            case 3: {
                                break;
                            }
                            case 4: {
                                break;
                            }
                            case 5: {
                                this.a.a();
                            }
                        }
                    }
                    if (n2 != 3) break;
                    this.a.b(4, 0);
                    return;
                }
                case 1: {
                    boolean bl = false;
                    if (n.a(3)) {
                        if (--this.l < 0) {
                            this.l = this.a.d.size() - 1;
                        }
                        bl = true;
                    }
                    if (n.a(1)) {
                        if (++this.l >= this.a.d.size()) {
                            this.l = 0;
                        }
                        bl = true;
                    }
                    if (bl) {
                        n.b();
                        this.o.a(n3, 0);
                        this.a((l)this.a.d.elementAt(this.l));
                    }
                    if (n2 != 2) break;
                    this.a((l)this.a.d.elementAt(this.l), n4);
                    return;
                }
                case 2: {
                    boolean bl = false;
                    if (n.a(3)) {
                        if (--this.m < 0) {
                            this.m = this.p.length - 1;
                        }
                        bl = true;
                    }
                    if (n.a(1)) {
                        if (++this.m >= this.p.length) {
                            this.m = 0;
                        }
                        bl = true;
                    }
                    if (bl) {
                        n.b();
                        this.o.a(n3, 0);
                        this.b(this.m);
                    }
                    if (n2 != 2) break;
                    z z2 = (z)object;
                    this.o.a(this.o.a + 1, z2.b % 2 > 0);
                    if (z2.b % 4 > 1) {
                        this.c(2);
                        return;
                    }
                    this.c(1);
                    return;
                }
                case 3: {
                    boolean bl = false;
                    if (n.a(3)) {
                        if (--this.n < 0) {
                            this.n = this.a.d.size() - 1;
                        }
                        bl = true;
                    }
                    if (n.a(1)) {
                        if (++this.n >= this.a.d.size()) {
                            this.n = 0;
                        }
                        bl = true;
                    }
                    if (bl) {
                        n.b();
                        this.o.a(n3, 0);
                        this.b((l)this.a.d.elementAt(this.n));
                    }
                    if (n2 != 2) break;
                    z z3 = (z)object;
                    this.o.a(this.o.a + 1, z3.b % 2 > 0);
                    if (z3.b % 4 > 1) {
                        this.c(2);
                        return;
                    }
                    this.c(1);
                    return;
                }
                case 4: {
                    if (n2 != 2) break;
                    if (this.o.b(this.o.a - 1) == 3) {
                        if (this.a.a(n4 + 1)) {
                            this.a.a(-1, "\u5b58\u6863\u5b8c\u6210", null, true);
                            this.a.a(new String[]{"stage", "4", "0"}, true);
                            return;
                        }
                        this.a.a(-1, "\u6b64\u5904\u4e0d\u884c", null, true);
                        return;
                    }
                    if (this.a.b(n4 + 1)) break;
                    this.a.a(-1, "\u65e0\u6548\u5b58\u6863", null, true);
                    return;
                }
                case 6: {
                    if (n2 != 2) break;
                    int n5 = this.o.a(this.o.a - 1);
                    z z4 = (z)this.o.c(this.o.a - 1);
                    if (n5 == 2) {
                        if (z4.b % 2 > 0) {
                            int n6 = 0;
                            while (n6 < this.k.size()) {
                                ((l)this.k.elementAt(n6)).b(z4);
                                ++n6;
                            }
                        } else {
                            ((l)object).b(z4);
                        }
                        a.a(z4.a, -1);
                        this.b(this.m);
                    } else {
                        if (z4.b % 2 > 0) {
                            int n7 = 0;
                            while (n7 < this.k.size()) {
                                ((l)this.k.elementAt(n7)).a(z4);
                                ++n7;
                            }
                        } else {
                            ((l)object).a(z4);
                        }
                        l l2 = (l)this.a.d.elementAt(this.n);
                        l2.a(5, 0, -z4.g[2], false);
                        this.b(l2);
                    }
                    this.o.b = 1;
                    return;
                }
                case 5: {
                    l l3 = (l)this.a.d.elementAt(this.l);
                    if (n2 == 2) {
                        boolean bl;
                        z z5;
                        l l4;
                        z z6 = (z)object;
                        if (n4 > 0) {
                            l4 = l3;
                            z5 = z6;
                            bl = true;
                        } else {
                            l4 = l3;
                            z5 = a.d(l3.i[this.o.b(this.o.a - 1)]);
                            bl = false;
                        }
                        l4.a(z5, bl);
                        this.a(l3);
                        this.o.b = 1;
                    }
                    if (n2 != 3) break;
                    this.a(l3);
                }
            }
        }
    }

    public final void a(Graphics graphics) {
        graphics.setColor(0);
        graphics.fillRect(0, 0, 176, 220);
        this.o.a(this, graphics);
        int n2 = this.o.a(this.o.a);
        if (n2 == 1 || n2 == 2 || n2 == 3) {
            d d2 = a.a("harrow");
            int n3 = (220 - d2.b()) / 2;
            int n4 = ++this.v % 5;
            d2.a(graphics, 0, 4 - n4, n3);
            d2.a(graphics, 1, 176 - d2.a() - 4 + n4, n3);
            graphics.setClip(0, 0, 176, 220);
        }
        if (this.o.a == 0) {
            boolean bl = false;
            a.a("gold").a(graphics, 120, 200);
            graphics.setColor(0xFFFFFF);
            ac.a(graphics, 134, 200, this.a.i, 0, false);
        }
    }

    public final boolean a(Graphics graphics, int n2) {
        int n3;
        int n4;
        int n5;
        int n6;
        l l2;
        int n7;
        int n8;
        int n9;
        int n10 = this.o.a(n2);
        if (n10 == 1) {
            n9 = this.o.c;
            n8 = this.o.e;
            n7 = (125 - this.o.d - 15) / 2 + 4;
            ac.a(graphics, n8, n7, n9, 95, 2);
            l2 = (l)this.a.d.elementAt(this.l);
            n6 = n8 + 3;
            n5 = n6 + 35;
            n4 = n6 + 60;
            n3 = n6 + 88;
            int n11 = n3 + 35;
            int n12 = n3 + 60;
            int n13 = n6 + 45;
            int n14 = n6 + 75;
            int n15 = n3 + 45;
            int n16 = n3 + 75;
            int n17 = n6 + 82;
            int n18 = n6 + 132;
            n7 = n7 - 2 + 2;
            graphics.setColor(0xFFFF00);
            graphics.drawString("\u4eba\u7269", n6, n7, 0);
            graphics.setColor(0xFFFFFF);
            graphics.drawString(l2.c, n5, n7, 0);
            graphics.setColor(0xFFFF00);
            graphics.drawString("\u804c\u4e1a", n3, n7, 0);
            graphics.setColor(0xFFFFFF);
            graphics.drawString(t.c[l2.m], n11, n7, 0);
            graphics.setColor(0xFFFF00);
            graphics.drawString("\u7b49\u7ea7", n6, n7 += 19, 0);
            graphics.setColor(0xFFFFFF);
            ac.a(graphics, n4, n7, (int)l2.a(0, 0), 2, false);
            graphics.setColor(0xFFFF00);
            graphics.drawString("\u654f\u6377", n3, n7, 0);
            graphics.setColor(0xFFFFFF);
            ac.a(graphics, n12, n7, (int)l2.a(8, 3), 2, false);
            graphics.setColor(0xFFFF00);
            graphics.drawString("\u653b\u51fb", n6, n7 += 19, 0);
            graphics.setColor(0xFFFFFF);
            ac.a(graphics, n4, n7, (int)l2.a(6, 3), 2, false);
            graphics.setColor(0xFFFF00);
            graphics.drawString("\u9632\u5fa1", n3, n7, 0);
            graphics.setColor(0xFFFFFF);
            ac.a(graphics, n12, n7, (int)l2.a(7, 3), 2, false);
            graphics.setColor(0xFFFF00);
            graphics.drawString("\u547d", n6, n7 += 19, 0);
            graphics.setColor(0xFFFFFF);
            ac.a(graphics, n13, n7, (int)l2.a(3, 0), 2, false);
            graphics.drawString("/", n13 + 1, n7, 0);
            ac.a(graphics, n14, n7, (int)l2.a(2, 3), 2, false);
            graphics.setColor(0xFFFF00);
            graphics.drawString("\u9b54", n3, n7, 0);
            graphics.setColor(0xFFFFFF);
            ac.a(graphics, n15, n7, (int)l2.a(5, 0), 2, false);
            graphics.drawString("/", n15 + 1, n7, 0);
            ac.a(graphics, n16, n7, (int)l2.a(4, 3), 2, false);
            graphics.setColor(0xFFFF00);
            graphics.drawString("\u7ecf\u9a8c", n6, n7 += 19, 0);
            graphics.setColor(0xFFFFFF);
            ac.a(graphics, n17, n7, (int)l2.a(1, 4), 2, false);
            graphics.drawString("/", n17 + 1, n7, 0);
            ac.a(graphics, n18, n7, (int)l2.a(1, 0), 2, false);
            this.o.f = n7 + 19 + 7;
        }
        if (n10 == 2) {
            n9 = this.o.c;
            n8 = this.o.e;
            n7 = (201 - this.o.d - 18) / 2 + 4;
            ac.a(graphics, n8, n7, n9, 19, 2);
            int n19 = n8 + 3;
            n6 = n19 + 32 + 4;
            n7 = n7 - 2 + 2;
            graphics.setColor(0xFFFF00);
            graphics.drawString("\u7c7b\u578b", n19, n7, 0);
            graphics.setColor(0xFFFFFF);
            graphics.drawString(this.q[this.m], n6, n7, 0);
            this.o.f = n7 + 19 + 10;
        }
        if (n10 == 3) {
            n9 = this.o.c;
            n8 = this.o.e;
            n7 = (163 - this.o.d - 18) / 2 + 4;
            ac.a(graphics, n8, n7, n9, 57, 2);
            l2 = (l)this.a.d.elementAt(this.n);
            n6 = n8 + 3;
            n5 = n6 + 35;
            n4 = n6 + 61;
            n3 = n6 + 91;
            n7 = n7 - 2 + 2;
            graphics.setColor(0xFFFF00);
            graphics.drawString("\u4eba\u7269", n6, n7, 0);
            graphics.setColor(0xFFFFFF);
            graphics.drawString(l2.c, n5, n7, 0);
            graphics.setColor(0xFFFF00);
            graphics.drawString("\u751f\u547d", n6, n7 += 19, 0);
            graphics.setColor(0xFFFFFF);
            ac.a(graphics, n4, n7, (int)l2.a(3, 0), 2, false);
            graphics.drawString("/", n4 + 3, n7, 0);
            ac.a(graphics, n3, n7, (int)l2.a(2, 3), 2, false);
            graphics.setColor(0xFFFF00);
            graphics.drawString("\u9b54\u6cd5", n6, n7 += 19, 0);
            graphics.setColor(0xFFFFFF);
            ac.a(graphics, n4, n7, (int)l2.a(5, 0), 2, false);
            graphics.drawString("/", n4 + 3, n7, 0);
            ac.a(graphics, n3, n7, (int)l2.a(4, 3), 2, false);
            this.o.f = n7 + 19 + 10;
        }
        return false;
    }

    public final boolean a(Graphics graphics, int n2, Object object, int n3, int n4, int n5) {
        int n6 = this.o.a(n2);
        if (n6 == 1) {
            z z2 = (z)object;
            graphics.setColor(0xFFFF00);
            graphics.drawString(this.u[n3], n4, n5, 0);
            graphics.setColor(0xFFFFFF);
            graphics.drawString(z2.c, n4 + 32 + 6, n5, 0);
            return true;
        }
        if (n6 == 2 || n6 == 3 || n6 == 5) {
            z z3 = (z)object;
            int n7 = z3.h - z3.i;
            n7 = n7 > 99 ? 99 : n7;
            int n8 = this.o.c - this.o.h - 6;
            if (n6 == 2 || n6 == 5) {
                if (!z3.c.equals("\u5378\u4e0b\u5f53\u524d\u88c5\u5907")) {
                    ac.a(graphics, n4 + n8, n5, n7, 2, false);
                    graphics.drawString("\u00d7", n4 + n8 - 16 - 16 + 4, n5, 0);
                }
            } else {
                ac.a(graphics, n4 + n8, n5, (int)z3.g[2], 2, false);
            }
        }
        return false;
    }

    public final boolean a(int n2) {
        int n3;
        int n4 = n3 = this.o.a > 0 ? this.o.a(1) : 0;
        if (n2 == 0 && n3 > 0 && n3 < 4) {
            return false;
        }
        return n2 <= this.o.a;
    }
}

