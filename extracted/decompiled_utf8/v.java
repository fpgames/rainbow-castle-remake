/*
 * Decompiled with CFR 0.152.
 * 
 * Could not load the following classes:
 *  javax.microedition.lcdui.Graphics
 */
import javax.microedition.lcdui.Graphics;

public final class v
extends u {
    private u e;

    public v(ad ad2) {
        super(ad2);
    }

    /*
     * Unable to fully structure code
     * Could not resolve type clashes
     */
    public final void a(boolean var1_1) {
        block5: {
            if (!var1_1) break block5;
            switch (this.c) {
                case 0: {
                    v0 = this;
                    v1 /* !! */  = new c(this.a);
                    ** GOTO lbl14
                }
                case 1: {
                    v0 = this;
                    v1 /* !! */  = new p(this.a);
                    ** GOTO lbl14
                }
                case 2: {
                    v0 = this;
                    v1 /* !! */  = new e(this.a);
lbl14:
                    // 3 sources

                    v0.e = v1 /* !! */ ;
                }
            }
            this.e.a(var1_1);
            return;
        }
        this.e.a(var1_1);
        this.e = null;
    }

    public final void a() {
        if (this.e != null) {
            this.e.a();
        }
    }

    public final void a(Graphics graphics) {
        if (this.e != null) {
            this.e.a(graphics);
        }
    }
}

