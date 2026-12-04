/*
 * Decompiled with CFR 0.152.
 * 
 * Could not load the following classes:
 *  javax.microedition.lcdui.Graphics
 */
import javax.microedition.lcdui.Graphics;

public final class c
extends u {
    private int e;
    private int f;
    private String[] g = new String[]{"other_0", "other_1", "other_2"};

    public c(ad ad2) {
        super(ad2);
    }

    public final void a(boolean bl) {
        if (bl) {
            int n2 = 0;
            while (n2 < this.g.length) {
                a.a("/other.bin", this.g[n2]);
                ++n2;
            }
            this.f = 0;
            this.e = 0;
            return;
        }
        int n3 = 0;
        while (n3 < this.g.length) {
            a.b(this.g[n3]);
            ++n3;
        }
    }

    public final void a() {
        int n2;
        int n3 = n2 = this.f == 2 ? 4 : 2;
        if (this.e > 14 * n2) {
            if (this.f < this.g.length - 1) {
                ++this.f;
                this.e = 0;
            } else {
                this.a.a(new String[]{"stage", "0", "1"}, false);
            }
        }
        ++this.e;
    }

    public final void a(Graphics graphics) {
        graphics.setColor(0xFFFFFF);
        graphics.fillRect(0, 0, 176, 220);
        d d2 = a.a(this.g[this.f]);
        int n2 = (176 - d2.a()) / 2;
        int n3 = (220 - d2.b()) / 2;
        d2.a(graphics, n2, n3);
    }
}

