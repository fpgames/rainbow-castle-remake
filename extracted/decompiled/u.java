/*
 * Decompiled with CFR 0.152.
 * 
 * Could not load the following classes:
 *  javax.microedition.lcdui.Graphics
 */
import javax.microedition.lcdui.Graphics;

public abstract class u {
    public ad a;
    public boolean b;
    public int c;
    public boolean d = true;

    public u(ad ad2) {
        this.a = ad2;
    }

    public final void a(boolean bl, int n2) {
        if (this.b != bl) {
            this.b = bl;
            this.a(bl);
        }
        this.c = n2;
        System.gc();
    }

    public void a(boolean bl) {
    }

    public abstract void a();

    public abstract void a(Graphics var1);

    public boolean a(int n2) {
        return true;
    }

    public boolean a(Graphics graphics, int n2) {
        return false;
    }

    public boolean a(Graphics graphics, int n2, Object object, int n3, int n4, int n5) {
        return false;
    }
}

