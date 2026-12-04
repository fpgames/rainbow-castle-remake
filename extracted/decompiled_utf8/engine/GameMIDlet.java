/*
 * Decompiled with CFR 0.152.
 * 
 * Could not load the following classes:
 *  javax.microedition.lcdui.Display
 *  javax.microedition.lcdui.Displayable
 *  javax.microedition.midlet.MIDlet
 */
package engine;

import javax.microedition.lcdui.Display;
import javax.microedition.lcdui.Displayable;
import javax.microedition.midlet.MIDlet;

public class GameMIDlet
extends MIDlet {
    private q a;

    public void startApp() {
        if (this.a == null) {
            try {
                this.a = new q(this);
                Display.getDisplay((MIDlet)this).setCurrent((Displayable)this.a);
                new Thread(this.a).start();
                return;
            }
            catch (Exception exception) {
                this.notifyDestroyed();
            }
        }
    }

    public void pauseApp() {
    }

    public void destroyApp(boolean bl) {
    }
}

