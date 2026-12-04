/*
 * Decompiled with CFR 0.152.
 * 
 * Could not load the following classes:
 *  javax.microedition.lcdui.Canvas
 *  javax.microedition.lcdui.Font
 *  javax.microedition.lcdui.Graphics
 *  javax.microedition.rms.RecordStore
 */
import engine.GameMIDlet;
import javax.microedition.lcdui.Canvas;
import javax.microedition.lcdui.Font;
import javax.microedition.lcdui.Graphics;
import javax.microedition.rms.RecordStore;

public final class q
extends Canvas
implements Runnable {
    private GameMIDlet d;
    private ad e;
    public static Font a = Font.getFont((int)0, (int)0, (int)8);
    public static boolean b;
    public static int c;
    private boolean f;
    private boolean g;
    private boolean h;

    static {
        c = 3;
    }

    public q(GameMIDlet gameMIDlet) {
        this.d = gameMIDlet;
        this.setFullScreenMode(true);
        this.f = true;
        q.d();
        ab.a().a(c * 33);
    }

    public final void keyPressed(int n2) {
        int n3 = this.getGameAction(n2);
        n3 = n3 == 0 || n3 >= 8 ? n2 : n3;
        n.a(true, n3);
    }

    public final void keyReleased(int n2) {
        int n3 = this.getGameAction(n2);
        n3 = n3 == 0 || n3 >= 8 ? n2 : n3;
        n.a(false, n3);
    }

    public final void hideNotify() {
        this.g = true;
        n.b();
        ab.a().b();
    }

    public final void showNotify() {
        this.g = false;
        n.b();
    }

    public final void run() {
        while (this.f) {
            if (!this.g) {
                long l2 = System.currentTimeMillis();
                if (this.e == null) {
                    this.e = new ad(this);
                }
                try {
                    this.e.e();
                    this.repaint();
                }
                catch (Exception exception) {
                    Exception exception2 = exception;
                    exception.printStackTrace();
                }
                this.serviceRepaints();
                long l3 = 71L - System.currentTimeMillis() + l2;
                if (l3 - 7L <= 0L) continue;
                try {
                    Thread.sleep(l3 - 7L);
                }
                catch (Exception exception) {}
                continue;
            }
            Thread.yield();
        }
        this.d.notifyDestroyed();
        this.d.destroyApp(true);
    }

    public final void paint(Graphics graphics) {
        graphics.translate(32, 50);
        graphics.setFont(a);
        if (this.h || this.e == null) {
            graphics.setColor(0);
            graphics.fillRect(0, 0, 176, 220);
            graphics.setColor(0xFFFFFF);
            graphics.drawString("\u8bfb\u53d6\u4e2d...", 112, 197, 0);
        } else {
            this.e.a(graphics);
        }
        graphics.translate(-32, -50);
        graphics.setClip(0, 0, 240, 320);
        graphics.setColor(0);
        graphics.fillRect(0, 0, 32, 320);
        graphics.fillRect(208, 0, 32, 320);
        graphics.fillRect(32, 0, 176, 50);
        graphics.fillRect(32, 270, 176, 50);
    }

    public final void a(boolean bl, int n2) {
        this.h = bl;
        if (bl) {
            this.repaint();
            this.serviceRepaints();
        }
    }

    public final void a() {
        a.a();
        this.e = null;
        System.gc();
    }

    public final void b() {
        this.f = false;
        q.c();
    }

    private static void c() {
        try {
            RecordStore recordStore = RecordStore.openRecordStore((String)"config", (boolean)true);
            byte[] byArray = new byte[]{(byte)c};
            if (recordStore.getNumRecords() > 0) {
                recordStore.setRecord(1, byArray, 0, byArray.length);
            } else {
                recordStore.addRecord(byArray, 0, byArray.length);
            }
            recordStore.closeRecordStore();
            return;
        }
        catch (Exception exception) {
            return;
        }
    }

    private static void d() {
        try {
            RecordStore recordStore = RecordStore.openRecordStore((String)"config", (boolean)false);
            byte[] byArray = recordStore.getRecord(1);
            c = byArray[0];
            recordStore.closeRecordStore();
            return;
        }
        catch (Exception exception) {
            return;
        }
    }
}

