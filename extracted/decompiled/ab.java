/*
 * Decompiled with CFR 0.152.
 * 
 * Could not load the following classes:
 *  javax.microedition.media.Manager
 *  javax.microedition.media.Player
 *  javax.microedition.media.control.VolumeControl
 */
import java.io.InputStream;
import javax.microedition.media.Manager;
import javax.microedition.media.Player;
import javax.microedition.media.control.VolumeControl;

public final class ab
implements Runnable {
    private static ab b;
    private Thread c;
    private Player d;
    private VolumeControl e;
    private int f = 100;
    public String a;
    private int g;

    private ab() {
    }

    public static ab a() {
        if (b == null) {
            b = new ab();
        }
        return b;
    }

    public final void a(int n2) {
        if (n2 != 0) {
            boolean bl = this.f == 0;
            this.f = n2;
            if (this.e != null) {
                this.e.setLevel(n2);
                return;
            }
            if (bl && this.a != null) {
                this.a(this.a, this.g);
                return;
            }
        } else {
            String string = this.a;
            this.f = 0;
            this.b();
            this.a = string;
        }
    }

    public final void a(String string, int n2) {
        while (this.c != null) {
            try {
                Thread.sleep(100L);
            }
            catch (Exception exception) {}
        }
        if (this.d != null) {
            this.b();
        }
        this.a = string;
        this.g = n2;
        if (this.f > 0) {
            this.c = new Thread(this);
            this.c.start();
        }
    }

    public final void run() {
        try {
            String string;
            InputStream inputStream;
            ab ab2;
            InputStream inputStream2 = this.getClass().getResourceAsStream("/audio/" + this.a);
            if (this.a.indexOf(".mid") >= 0) {
                ab2 = this;
                inputStream = inputStream2;
                string = "audio/midi";
            } else {
                ab2 = this;
                inputStream = inputStream2;
                string = "audio/x-wav";
            }
            ab2.d = Manager.createPlayer((InputStream)inputStream, (String)string);
            if (this.d.getState() == 100) {
                this.d.realize();
            }
            if (this.d.getState() == 200) {
                this.d.prefetch();
            }
            this.e = (VolumeControl)this.d.getControl("VolumeControl");
            this.e.setLevel(this.f);
            this.d.setLoopCount(this.g);
            this.d.start();
        }
        catch (Exception exception) {}
        this.c = null;
    }

    public final void b() {
        try {
            if (this.d != null) {
                if (this.d.getState() == 400) {
                    this.d.stop();
                }
                if (this.d.getState() == 300) {
                    this.d.deallocate();
                }
                this.d.close();
                this.d = null;
                this.e = null;
            }
        }
        catch (Exception exception) {}
        this.a = null;
    }
}

