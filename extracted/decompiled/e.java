/*
 * Decompiled with CFR 0.152.
 * 
 * Could not load the following classes:
 *  javax.microedition.lcdui.Graphics
 */
import javax.microedition.lcdui.Graphics;

public final class e
extends u {
    private int e;
    private int f;

    public e(ad ad2) {
        super(ad2);
    }

    public final void a(boolean bl) {
        if (bl) {
            l l2 = (l)this.a.d.elementAt(0);
            if (l2.o) {
                this.e = 0;
            }
            if (!l2.o) {
                this.e = 1;
            }
        }
    }

    public final void a() {
        if (this.e == 0 && this.f == 28) {
            this.a.a(new String[]{"reset"}, true);
        }
        if (this.e == 1 && this.f == 28) {
            this.a.a(new String[]{"reset"}, true);
        }
        ++this.f;
    }

    public final void a(Graphics graphics) {
        String string;
        graphics.setClip(0, 0, 176, 220);
        graphics.setColor(0);
        graphics.fillRect(0, 0, 176, 220);
        if (this.e == 0) {
            graphics.setColor(0xFFFFFF);
            string = "\u6e38\u620f\u7ed3\u675f";
            graphics.drawString(string, (176 - ac.a(string)) / 2, 102, 0);
        }
        if (this.e == 1) {
            graphics.setColor(0xFFFFFF);
            string = "\u6e38\u620f\u901a\u5173";
            graphics.drawString(string, (176 - ac.a(string)) / 2, 102, 0);
        }
    }
}

