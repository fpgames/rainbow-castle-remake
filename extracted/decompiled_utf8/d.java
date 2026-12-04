/*
 * Decompiled with CFR 0.152.
 * 
 * Could not load the following classes:
 *  javax.microedition.lcdui.Graphics
 *  javax.microedition.lcdui.Image
 */
import java.io.DataInputStream;
import javax.microedition.lcdui.Graphics;
import javax.microedition.lcdui.Image;

public final class d {
    private Image a;
    private boolean b;
    private int c;
    private int d;
    private short[] e;
    private short[] f;

    private void c() {
        int n2 = this.a.getWidth() / this.c;
        int n3 = this.a.getHeight() / this.d;
        this.e = new short[n2 * n3];
        this.f = new short[n2 * n3];
        int n4 = 0;
        int n5 = 0;
        while (n4 < n3) {
            int n6 = 0;
            while (n6 < n2) {
                this.e[n5] = (short)(n6 * this.c);
                this.f[n5] = (short)(n4 * this.d);
                ++n5;
                ++n6;
            }
            ++n4;
        }
    }

    public d(DataInputStream dataInputStream, int n2) {
        this.a = d.a(dataInputStream, n2);
    }

    public d(DataInputStream dataInputStream, int n2, int n3, int n4) {
        this.b = true;
        this.c = n3;
        this.d = n4;
        this.a = d.a(dataInputStream, n2);
        this.c();
    }

    public d(DataInputStream dataInputStream, int n2, int n3) {
        this.b = true;
        this.a = d.a(dataInputStream, n2);
        this.c = this.a.getWidth() / n3;
        this.d = this.a.getHeight();
        this.c();
    }

    private static Image a(DataInputStream dataInputStream, int n2) {
        int n3 = 0;
        try {
            n3 = n2 > 0 ? dataInputStream.read(ac.c, 0, n2) : dataInputStream.read(ac.c);
        }
        catch (Exception exception) {
            Exception exception2 = exception;
            exception.printStackTrace();
        }
        return Image.createImage((byte[])ac.c, (int)0, (int)n3);
    }

    public final int a() {
        if (this.b) {
            return this.c;
        }
        return this.a.getWidth();
    }

    public final int b() {
        if (this.b) {
            return this.d;
        }
        return this.a.getHeight();
    }

    public final void a(Graphics graphics, int n2, int n3) {
        graphics.setClip(0, 0, 176, 220);
        graphics.drawImage(this.a, n2, n3, 0);
    }

    public final void a(Graphics graphics, int n2, int n3, int n4) {
        graphics.setClip(n3, n4, this.c, this.d);
        graphics.drawImage(this.a, n3 - this.e[n2], n4 - this.f[n2], 0);
    }
}

