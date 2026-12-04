/*
 * Decompiled with CFR 0.152.
 * 
 * Could not load the following classes:
 *  javax.microedition.lcdui.Graphics
 */
import java.util.Vector;
import javax.microedition.lcdui.Graphics;

public final class r
extends u {
    public boolean e = true;
    public int[] f;
    public Vector g = new Vector();
    private Vector h = new Vector();
    private Vector i = new Vector();
    private y j;
    private short[] k;

    public r(ad ad2) {
        super(ad2);
        short[][] sArrayArray = new short[3][];
        short[] sArray = new short[7];
        sArray[0] = 123;
        sArray[1] = 6;
        sArray[2] = 2;
        sArray[5] = -1;
        sArray[6] = -1;
        sArrayArray[0] = sArray;
        short[] sArray2 = new short[7];
        sArray2[0] = 51;
        sArray2[1] = 2;
        sArray2[4] = 1;
        sArray2[5] = -1;
        sArray2[6] = -1;
        sArrayArray[1] = sArray2;
        short[] sArray3 = new short[7];
        sArray3[0] = 51;
        sArray3[1] = 2;
        sArray3[4] = 1;
        sArray3[5] = -1;
        sArray3[6] = -1;
        sArrayArray[2] = sArray3;
        this.j = new y(new Vector[]{this.g, this.h, this.i}, sArrayArray);
        short[] sArray4 = new short[13];
        sArray4[1] = 1;
        sArray4[2] = 2;
        sArray4[3] = 3;
        sArray4[4] = 4;
        sArray4[5] = 5;
        sArray4[6] = 6;
        sArray4[7] = 7;
        sArray4[8] = 10;
        sArray4[9] = 11;
        sArray4[10] = 12;
        sArray4[11] = 13;
        sArray4[12] = 14;
        this.k = sArray4;
        ac.a(this.h, new String[]{"\u8d2d\u4e70", "\u53d6\u6d88"}, null, null);
        ac.a(this.i, new String[]{"\u5356\u51fa", "\u53d6\u6d88"}, null, null);
    }

    public final void a(boolean bl) {
        if (bl) {
            this.j.a();
            if (this.e) {
                this.b();
                return;
            }
            this.c();
        }
    }

    private void b() {
        this.g.removeAllElements();
        int n2 = 0;
        while (n2 < this.f.length) {
            z z2 = a.d(this.f[n2]);
            a.d(this.f[n2]).j = 1;
            this.g.addElement(z2);
            ++n2;
        }
    }

    private void c() {
        a.b(this.k, this.g, 2);
        int n2 = 0;
        while (n2 < this.g.size()) {
            z z2 = (z)this.g.elementAt(n2);
            if (z2.h == z2.i) {
                this.g.removeElementAt(n2--);
            }
            ++n2;
        }
    }

    public final void a() {
        if (this.a.n.a()) {
            int n2 = this.j.b();
            int n3 = this.j.a(this.j.a);
            int n4 = this.j.b(this.j.a);
            z z2 = (z)this.j.c(0);
            switch (n3) {
                case 0: {
                    if (n2 == 2 && this.e && this.a.i < z2.e) {
                        this.j.b = 1;
                        this.a.a(-1, "\u4e70\u4e0d\u8d77\u4e86", null, true);
                    }
                    if (n2 != 3) break;
                    this.a.b(4, 0);
                    return;
                }
                case 1: 
                case 2: {
                    if (n2 != 2) break;
                    if (n4 == 0) {
                        if (this.e) {
                            this.a.i -= z2.e;
                            a.a(z2.a, 1);
                        } else {
                            this.a.i += z2.e * 70 / 100;
                            a.a(z2.a, -1);
                            this.c();
                        }
                    }
                    this.j.a(0, 0);
                    this.j.b = 1;
                }
            }
        }
    }

    public final void a(Graphics graphics) {
        graphics.setColor(0);
        graphics.fillRect(0, 0, 176, 220);
        this.j.a(this, graphics);
        a.a("gold").a(graphics, 120, 200);
        graphics.setColor(0xFFFFFF);
        ac.a(graphics, 134, 200, this.a.i, 0, false);
    }

    public final boolean a(Graphics graphics, int n2) {
        z z2 = (z)this.j.c(n2);
        int n3 = this.j.a(n2);
        if (this.e || n3 > 0) {
            return false;
        }
        int n4 = this.j.c;
        int n5 = this.j.e;
        ac.a(graphics, n5, 28, n4, 14, 4);
        if (z2 != null) {
            int n6 = z2.e * 70 / 100;
            graphics.setColor(0xFFFFFF);
            graphics.drawString("\u5356\u51fa\u4ef7\u683c", n5 + 0, 26, 0);
            ac.a(graphics, n5 + 72, 26, n6, 0, false);
        }
        this.j.f = 56;
        return false;
    }

    public final boolean a(Graphics graphics, int n2, Object object, int n3, int n4, int n5) {
        int n6 = this.j.a(n2);
        if (n6 == 0) {
            int n7 = this.j.c - this.j.h - 6;
            z z2 = (z)object;
            if (this.e) {
                ac.a(graphics, n4 + n7, n5, (int)z2.e, 2, false);
            } else {
                ac.a(graphics, n4 + n7, n5, z2.h - z2.i, 2, false);
                graphics.drawString("\u00d7", n4 + n7 - 16 - 16 + 4, n5, 0);
            }
        }
        return false;
    }
}

