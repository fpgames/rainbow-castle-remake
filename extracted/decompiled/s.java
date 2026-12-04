/*
 * Decompiled with CFR 0.152.
 * 
 * Could not load the following classes:
 *  javax.microedition.lcdui.Graphics
 */
import java.util.Vector;
import javax.microedition.lcdui.Graphics;

public final class s {
    public ad a;
    private boolean d;
    public int b;
    public int c;
    private String e;
    private String f;
    private String g;
    private Vector h = new Vector();
    private int i;
    private int j;
    private int k;
    private boolean l;
    private boolean m;
    private int n;
    private int o;
    private int p;
    private int q;

    public s(ad ad2) {
        this.a = ad2;
    }

    public final boolean a() {
        return !this.d;
    }

    public final void a(String string, String string2, String string3, boolean bl) {
        if (this.d) {
            return;
        }
        ++this.a.a;
        ++this.a.c;
        this.e = string;
        this.f = string2;
        this.g = string3;
        this.l = bl;
        this.m = true;
        this.d = true;
        this.o = 0;
        this.k = 0;
        this.j = 0;
        if (bl) {
            this.p = ac.a(string2);
            this.q = 19;
            this.b = (176 - this.p) / 2;
            this.c = (220 - this.q) / 2;
            this.k = string2.length();
        } else {
            this.p = 160;
            this.q = 38;
            this.b = 8;
            this.c = 220 - this.q - 8;
        }
        if (string3 != null) {
            this.i = 0;
            this.h.removeAllElements();
            int n2 = 0;
            int n3 = 0;
            while (n3 < string3.length()) {
                if (string3.charAt(n3) == '|') {
                    this.h.addElement(string3.substring(n2, n3));
                    n2 = n3 + 1;
                }
                ++n3;
            }
            this.h.addElement(string3.substring(n2, string3.length()));
        }
    }

    public final void b() {
        if (!this.d) {
            return;
        }
        if (!this.m) {
            boolean bl = false;
            if (this.l) {
                if (++this.o > 16) {
                    bl = true;
                }
            } else {
                if (n.a(4)) {
                    this.m = true;
                    this.j = this.k - 1;
                    if (this.k == this.f.length()) {
                        bl = true;
                    }
                }
                if (this.g != null) {
                    if (n.a(3) && --this.i < 0) {
                        this.i = 0;
                    }
                    if (n.a(1) && ++this.i >= this.h.size()) {
                        this.i = this.h.size() - 1;
                    }
                }
                n.b();
            }
            if (bl) {
                if (this.g != null) {
                    this.a.j = this.i;
                }
                this.d = false;
                --this.a.a;
                --this.a.c;
            }
        } else {
            this.o = 0;
        }
        ++this.n;
    }

    public final void a(Graphics graphics) {
        int n2;
        if (!this.d) {
            return;
        }
        ac.a(graphics, this.b, this.c, this.p, this.q, 4);
        int n3 = 0;
        int n4 = this.b + 0;
        int n5 = this.c + 2 - 2;
        graphics.setColor(0xFFFFFF);
        if (this.j == 0 && this.e != null) {
            graphics.setColor(0xFFFF00);
            graphics.drawString(this.e, n4, n5, 0);
            graphics.drawChar('\uff1a', n4 += ac.a(this.e), n5, 0);
            n4 += ac.a('\uff1a');
            graphics.setColor(0xFFFFFF);
        }
        int n6 = 0;
        while (n6 < this.k) {
            block22: {
                block21: {
                    if (this.f.charAt(n6) != '\\') break block21;
                    n2 = this.f.charAt(n6 + 1);
                    if (n2 == 98) {
                        graphics.setColor(0xFFFF00);
                    }
                    if (n2 == 99) {
                        graphics.setColor(0xFFFFFF);
                    }
                    if (n2 == 110 && n6 >= this.j) {
                        n4 += this.p;
                    }
                    if (n6 >= this.k - 1) {
                        ++this.k;
                    }
                    ++n6;
                    if (n2 != 34) break block22;
                }
                if (n6 >= this.j) {
                    if (n4 - this.b > this.p - 16 - 0) {
                        if (++n3 >= 2) {
                            this.k = n6 + 1;
                            this.m = false;
                            break;
                        }
                        n4 = this.b + 0;
                        n5 += 19;
                    }
                    graphics.drawSubstring(this.f, n6, 1, n4, n5, 0);
                    n4 += ac.a(this.f.charAt(n6));
                }
            }
            ++n6;
        }
        if (this.m) {
            n6 = this.f.length();
            if (this.k < n6) {
                this.k += 2;
                if (this.k >= n6) {
                    this.k = n6;
                }
            } else {
                this.m = false;
            }
        }
        if (!this.m && this.g != null) {
            n5 += 19;
            n6 = this.b + 0;
            n2 = 0;
            while (n2 < this.h.size()) {
                String string = (String)this.h.elementAt(n2);
                int n7 = ac.a(string);
                if (n2 == this.i) {
                    graphics.setColor(12432128);
                    graphics.fillRect(n6, n5 + 2, n7 + 8, 19);
                }
                graphics.setColor(0xFFFFFF);
                graphics.drawString(string, n6 + 4, n5 + 2, 0);
                n6 += n7 + 8;
                ++n2;
            }
        }
    }
}

