/*
 * Decompiled with CFR 0.152.
 * 
 * Could not load the following classes:
 *  javax.microedition.lcdui.Graphics
 *  javax.microedition.rms.RecordStore
 */
import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.DataInputStream;
import java.io.DataOutputStream;
import java.util.Vector;
import javax.microedition.lcdui.Graphics;
import javax.microedition.rms.RecordStore;

public final class ad {
    private q o;
    private boolean p;
    public int a;
    public int b;
    public int c;
    private boolean q;
    public Vector d = new Vector();
    public Vector e = new Vector();
    public String f;
    public String g = "4*2*3";
    public byte h = (byte)2;
    public int i;
    public int j;
    public int k;
    public int l;
    public int m;
    private boolean r;
    private Object[] s = new Object[10];
    private m t = new m(79);
    private boolean u;
    private Object[] v = new Object[1];
    private v w;
    private ag x;
    private j y;
    private r z;
    private h A;
    private u[] B;
    private int C = -1;
    public s n = new s(this);
    private o D = new o(this);
    private int E;
    private String[] F;
    private boolean G;
    private int H;

    public ad(q q2) {
        this.o = q2;
        this.a(true, 0);
        this.w = new v(this);
        this.x = new ag(this);
        this.z = new r(this);
        this.y = new j(this);
        this.A = new h(this);
        this.B = new u[5];
        this.B[0] = this.w;
        this.B[1] = this.x;
        this.B[2] = this.z;
        this.B[3] = this.y;
        this.B[4] = this.A;
        this.t.b();
        this.t.a(new String[]{"init"});
        this.a(false, 0);
    }

    private void a(boolean bl, int n2) {
        this.o.a(bl, n2);
    }

    public final void a() {
        this.o.b();
    }

    private void f() {
        this.a(true, 0);
        a.a("1*1*1", new ae("1*1*1"));
        a.a("1*1*2", new ae("1*1*2"));
        a.a("4*1*1", new ae("4*1*1"));
        a.a("4*2*2", new ae("4*2*2"));
        a.a("4*2*3", new ae("4*2*3"));
        a.a("still", new af(this));
        a.a("manual", new ai(this));
        a.a("auto", new ah(this));
        a.a("serial", new i(this));
        ac.a("/event.bin", -1);
        a.b(ac.d);
        ac.d = null;
        System.gc();
        ac.a("/property.bin", -1);
        a.a(ac.d);
        ac.d = null;
        System.gc();
        ac.a("/item.bin", -1);
        a.d(ac.d);
        ac.d = null;
        System.gc();
        a.a("/other/10.png", "icon", 12, 12);
        a.a("/other/11.png", "harrow", 8, 11);
        a.a("/other/12.png", "varrow");
        a.a("/other/13.png", "gold");
        this.a(false, 0);
        if (q.b) {
            this.b(0, 1);
            return;
        }
        this.b(0, 0);
        q.b = true;
    }

    public final boolean a(Object[] objectArray, boolean bl) {
        int n2;
        if (objectArray == null || objectArray.length < 1) {
            return false;
        }
        if (objectArray instanceof String[]) {
            this.v[0] = objectArray;
            objectArray = this.v;
        }
        Object[] objectArray2 = null;
        if (bl && this.t.a > 0) {
            objectArray2 = new Object[this.t.a];
            n2 = 0;
            while (n2 < objectArray2.length) {
                objectArray2[n2] = this.t.a();
                ++n2;
            }
        }
        n2 = 0;
        while (n2 < objectArray.length) {
            this.t.a(objectArray[n2]);
            ++n2;
        }
        if (objectArray2 != null) {
            n2 = 0;
            while (n2 < objectArray2.length) {
                this.t.a((String[])objectArray2[n2]);
                ++n2;
            }
        }
        return true;
    }

    private static int a(Vector vector, int n2) {
        int n3 = 0;
        while (n3 < vector.size()) {
            if (((l)vector.elementAt((int)n3)).b == n2) {
                return n3;
            }
            ++n3;
        }
        return -1;
    }

    private void g() {
        block0: while (this.t.a >= 1) {
            int n2;
            int n3;
            int n4;
            String[] stringArray = (String[])this.t.a();
            if (stringArray[0].equals("if")) {
                n4 = 1;
                if (!this.D.a(stringArray[1])) {
                    do {
                        if ((stringArray = (String[])this.t.a())[0].equals("if")) {
                            ++n4;
                        }
                        if (!stringArray[0].equals("end")) continue;
                        --n4;
                    } while (stringArray != null && n4 != 0);
                    continue;
                }
            }
            if (stringArray[0].equals("end")) continue;
            this.u = true;
            if (stringArray[0].equals("halt")) {
                this.t.b();
                return;
            }
            if (stringArray[0].equals("say")) {
                this.a(Integer.parseInt(stringArray[1]), stringArray[2], null, false);
                return;
            }
            if (stringArray[0].equals("choose")) {
                this.a(Integer.parseInt(stringArray[1]), stringArray[2], stringArray[3], false);
                return;
            }
            if (stringArray[0].equals("info")) {
                this.a(-1, stringArray[1], null, true);
                return;
            }
            if (stringArray[0].equals("fight")) {
                this.a(stringArray);
                return;
            }
            if (stringArray[0].equals("trigger")) {
                this.a(a.b(Integer.parseInt(stringArray[1])), false);
                continue;
            }
            if (stringArray[0].equals("item")) {
                a.a(Integer.parseInt(stringArray[1]), Integer.parseInt(stringArray[2]));
                continue;
            }
            if (stringArray[0].equals("money")) {
                this.i += Integer.parseInt(stringArray[1]);
                continue;
            }
            if (stringArray[0].equals("backward")) {
                this.A.c(0).b();
                return;
            }
            if (stringArray[0].equals("map")) {
                this.A.a(Integer.parseInt(stringArray[1]), Integer.parseInt(stringArray[2]), Integer.parseInt(stringArray[3]), Integer.parseInt(stringArray[4]));
                continue;
            }
            if (stringArray[0].equals("caction")) {
                this.s[Integer.parseInt((String)stringArray[1])] = ac.a(stringArray[2], '/', ',');
                continue;
            }
            if (stringArray[0].equals("saction")) {
                this.A.c((int)Integer.parseInt((String)stringArray[1])).g = (Object[])this.s[Integer.parseInt(stringArray[2])];
                return;
            }
            if (stringArray[0].equals("cserial")) {
                this.s[Integer.parseInt((String)stringArray[1])] = new m(ac.a(stringArray[2], '/', ','));
                continue;
            }
            if (stringArray[0].equals("sserial")) {
                this.A.c(Integer.parseInt(stringArray[1])).a((m)this.s[Integer.parseInt(stringArray[2])]);
                return;
            }
            if (stringArray[0].equals("scenter")) {
                this.A.w = this.A.c(Integer.parseInt(stringArray[1]));
                continue;
            }
            if (stringArray[0].equals("pcenter")) {
                n4 = Integer.parseInt(stringArray[1]);
                n3 = Integer.parseInt(stringArray[2]);
                int n5 = Integer.parseInt(stringArray[3]);
                this.A.a(n4 * 16 + 8, n3 * 16 + 12, n5);
                return;
            }
            if (stringArray[0].equals("csprite")) {
                this.c(stringArray);
                continue;
            }
            if (stringArray[0].equals("dsprite")) {
                this.A.b(Integer.parseInt(stringArray[1]));
                continue;
            }
            if (stringArray[0].equals("control")) {
                this.A.c(Integer.parseInt(stringArray[1])).a(a.d(stringArray[2]));
                continue;
            }
            if (stringArray[0].equals("msprite")) {
                n4 = Integer.parseInt(stringArray[1]);
                n3 = Integer.parseInt(stringArray[2]);
                int n6 = Integer.parseInt(stringArray[3]);
                n2 = Integer.parseInt(stringArray[4]);
                this.A.c(n4).a(n3, n6, (byte)n2);
                continue;
            }
            if (stringArray[0].equals("aplayer")) {
                n4 = Integer.parseInt(stringArray[1]);
                if (ad.a(this.d, n4) >= 0 || ad.a(this.e, n4) >= 0) continue;
                this.d.addElement(new l(n4, false));
                continue;
            }
            if (stringArray[0].equals("dplayer")) {
                n4 = Integer.parseInt(stringArray[1]);
                n3 = ad.a(this.d, n4);
                if (n3 < 0) continue;
                this.d.removeElementAt(n3);
                continue;
            }
            if (stringArray[0].equals("fplayer")) {
                n4 = Integer.parseInt(stringArray[1]);
                n3 = ad.a(this.d, n4);
                if (n3 < 0) continue;
                this.e.addElement((l)this.d.elementAt(n3));
                this.d.removeElementAt(n3);
                continue;
            }
            if (stringArray[0].equals("jplayer")) {
                n4 = Integer.parseInt(stringArray[1]);
                n3 = ad.a(this.e, n4);
                if (n3 < 0) continue;
                this.d.addElement(this.e.elementAt(n3));
                this.e.removeElementAt(n3);
                continue;
            }
            if (stringArray[0].equals("sanimation")) {
                ae ae2 = a.c(stringArray[1]);
                if (ae2 == null) continue;
                this.A.c(0).a(ae2);
                this.g = stringArray[1];
                continue;
            }
            if (stringArray[0].equals("splayer")) {
                this.f = "sprite_" + stringArray[1];
                this.A.a(this.f);
                continue;
            }
            if (stringArray[0].equals("state")) {
                this.e(Integer.parseInt(stringArray[1]), Integer.parseInt(stringArray[2]));
                continue;
            }
            if (stringArray[0].equals("init")) {
                this.f();
                return;
            }
            if (stringArray[0].equals("stage")) {
                this.b(Integer.parseInt(stringArray[1]), Integer.parseInt(stringArray[2]));
                continue;
            }
            if (stringArray[0].equals("scene")) {
                this.a(Integer.parseInt(stringArray[1]), Integer.parseInt(stringArray[2]), Integer.parseInt(stringArray[3]), Integer.parseInt(stringArray[4]));
                continue;
            }
            if (stringArray[0].equals("black")) {
                this.E = Integer.parseInt(stringArray[1]);
                this.F = stringArray;
                ++this.a;
                ++this.c;
                return;
            }
            if (stringArray[0].equals("save")) {
                this.a(Integer.parseInt(stringArray[1]));
                continue;
            }
            if (stringArray[0].equals("load")) {
                this.b(Integer.parseInt(stringArray[1]));
                continue;
            }
            if (stringArray[0].equals("reset")) {
                this.o.a();
                return;
            }
            if (stringArray[0].equals("shop")) {
                this.b(stringArray);
                return;
            }
            if (stringArray[0].equals("magic")) {
                this.a(Integer.parseInt(stringArray[1]), Integer.parseInt(stringArray[2]));
                continue;
            }
            if (stringArray[0].equals("equip")) {
                n4 = Integer.parseInt(stringArray[1]);
                n3 = 0;
                while (true) {
                    if (n3 >= this.d.size()) continue block0;
                    l l2 = (l)this.d.elementAt(n3);
                    if (l2.b == n4) {
                        n2 = Integer.parseInt(stringArray[2]);
                        if (!a.b(n2, 1)) continue block0;
                        l2.a(a.d(n2), true);
                        continue block0;
                    }
                    ++n3;
                }
            }
            if (stringArray[0].equals("psound")) {
                ab.a().a(stringArray[1], Integer.parseInt(stringArray[2]));
                continue;
            }
            if (stringArray[0].equals("ssound")) {
                ab.a().b();
                continue;
            }
            if (stringArray[0].equals("csound")) {
                q.c = Integer.parseInt(stringArray[1]);
                ab.a().a(q.c * 33);
                continue;
            }
            if (stringArray[0].equals("delay")) {
                this.b = Integer.parseInt(stringArray[1]);
                return;
            }
            if (stringArray[0].equals("show")) {
                this.A.c((int)Integer.parseInt((String)stringArray[1])).a = stringArray[1].equals("1");
                continue;
            }
            if (!stringArray[0].equals("film")) continue;
            this.G = stringArray[1].equals("1");
        }
        return;
    }

    public final void a(int n2, int n3) {
        int n4 = 0;
        while (n4 < this.d.size()) {
            l l2 = (l)this.d.elementAt(n4);
            if (l2.b == n2) {
                int n5 = 0;
                while (n5 < l2.g.length) {
                    if (l2.g[n5] == 0) {
                        l2.g[n5] = (short)n3;
                        return;
                    }
                    ++n5;
                }
                return;
            }
            ++n4;
        }
    }

    private void a(String[] stringArray) {
        this.k = Integer.parseInt(stringArray[1]);
        this.m = Integer.parseInt(stringArray[2]);
        this.y.e = "effect_" + stringArray[3];
        int n2 = 0;
        while (n2 < this.d.size()) {
            this.y.a((l)this.d.elementAt(n2));
            ++n2;
        }
        n2 = Integer.parseInt(stringArray[4]);
        int n3 = 0;
        while (n3 < n2) {
            this.y.a(new l(Integer.parseInt(stringArray[n3 + 5]), true));
            ++n3;
        }
        this.b = 14;
        this.b(3, 0);
    }

    private void b(String[] stringArray) {
        if (Integer.parseInt(stringArray[1]) == 0) {
            this.z.e = true;
            int[] nArray = new int[stringArray.length - 2];
            int n2 = 2;
            while (n2 < stringArray.length) {
                nArray[n2 - 2] = Integer.parseInt(stringArray[n2]);
                ++n2;
            }
            this.z.f = nArray;
        } else {
            this.z.e = false;
        }
        this.b(2, 0);
    }

    private void e(int n2, int n3) {
        int n4 = 0;
        while (n4 < this.d.size()) {
            l l2 = (l)this.d.elementAt(n4);
            if (n2 >= 0) {
                boolean bl;
                l l3;
                l2.a(3, 0, n2, true);
                if (n2 >= 0) {
                    l3 = l2;
                    bl = false;
                } else {
                    l3 = l2;
                    bl = l3.o = true;
                }
            }
            if (n2 == -1) {
                l2.a(3, 0, l2.a(2, 3), true);
                l2.o = false;
            }
            if (n3 >= 0) {
                l2.a(5, 0, n3, true);
            }
            if (n3 == -1) {
                l2.a(5, 0, l2.a(4, 3), true);
            }
            ++n4;
        }
    }

    private void a(int n2, int n3, int n4, int n5) {
        this.a(true, 0);
        ac.a("/scene.bin", n2);
        this.A.a(ac.d, n2, n3, n4, n5);
        this.q = false;
        if (this.A.r != null) {
            this.a(this.A.r, true);
        }
        ac.d = null;
        n.b();
        System.gc();
        this.a(false, 0);
    }

    public final void b(int n2, int n3) {
        this.a(this.B[n2].d, 0);
        if (this.C != -1) {
            this.B[this.C].a(false, n3);
        }
        this.B[n2].c = n3;
        this.B[n2].a(true, n3);
        this.C = n2;
        n.b();
        this.a(false, 0);
    }

    private void c(String[] stringArray) {
        int n2 = Integer.parseInt(stringArray[1]);
        String string = stringArray[2];
        int n3 = Integer.parseInt(stringArray[3]);
        int n4 = Integer.parseInt(stringArray[4]);
        byte by = (byte)Integer.parseInt(stringArray[5]);
        byte by2 = (byte)Integer.parseInt(stringArray[6]);
        byte by3 = (byte)Integer.parseInt(stringArray[7]);
        byte by4 = (byte)Integer.parseInt(stringArray[8]);
        ae ae2 = a.c(stringArray[9]);
        String string2 = "sprite_" + stringArray[10];
        af af2 = a.d(stringArray[11]);
        m m2 = (m)this.s[Integer.parseInt(stringArray[12])];
        byte by5 = (byte)Integer.parseInt(stringArray[13]);
        Object[] objectArray = (Object[])this.s[Integer.parseInt(stringArray[14])];
        this.A.s.addElement(string2);
        a.a("/sprite.bin", string2, Integer.parseInt(stringArray[15]), Integer.parseInt(stringArray[16]));
        g g2 = new g(n2, string, n3, n4, by, by2, by3, by4, ae2, string2, af2, m2, by5, objectArray);
        g2.a(this.A.g, this.A.h, this.A.l);
        this.A.a(g2);
    }

    public final void a(int n2, String string, String string2, boolean bl) {
        String string3 = n2 >= 0 ? this.A.c((int)n2).i : null;
        this.n.a(string3, string, string2, bl);
        this.p = true;
    }

    public final boolean a(int n2) {
        g g2 = this.A.c(0);
        if (!this.A.p) {
            return false;
        }
        int n3 = 0;
        while (n3 < this.A.q.length / 2) {
            if (g2.u == this.A.q[n3 * 2] && g2.v == this.A.q[n3 * 2 + 1]) {
                return false;
            }
            ++n3;
        }
        ByteArrayOutputStream byteArrayOutputStream = new ByteArrayOutputStream();
        DataOutputStream dataOutputStream = new DataOutputStream(byteArrayOutputStream);
        try {
            int n4;
            RecordStore recordStore = RecordStore.openRecordStore((String)"record", (boolean)true);
            Vector[] vectorArray = new Vector[]{this.d, this.e};
            int n5 = 0;
            while (n5 < vectorArray.length) {
                dataOutputStream.writeInt(vectorArray[n5].size());
                n4 = 0;
                while (n4 < vectorArray[n5].size()) {
                    l l2 = (l)vectorArray[n5].elementAt(n4);
                    dataOutputStream.writeInt(l2.b);
                    l2.a(dataOutputStream);
                    ++n4;
                }
                ++n5;
            }
            a.a(dataOutputStream);
            a.b(dataOutputStream);
            dataOutputStream.writeInt(this.i);
            dataOutputStream.writeUTF(this.g);
            dataOutputStream.writeUTF(this.f);
            dataOutputStream.writeByte(this.h);
            dataOutputStream.writeInt(this.A.e);
            dataOutputStream.writeInt(g2.u);
            dataOutputStream.writeInt(g2.v);
            dataOutputStream.writeInt(g2.E);
            dataOutputStream.writeInt(this.A.o);
            byte[] byArray = w.a(byteArrayOutputStream.toByteArray());
            byteArrayOutputStream.close();
            if (recordStore.getNumRecords() > 2) {
                recordStore.setRecord(n2, byArray, 0, byArray.length);
            } else {
                n4 = 1;
                while (n4 < 4) {
                    if (n4 == n2) {
                        recordStore.addRecord(byArray, 0, byArray.length);
                    } else {
                        recordStore.addRecord(new byte[4], 0, 4);
                    }
                    ++n4;
                }
            }
            recordStore.closeRecordStore();
        }
        catch (Exception exception) {
            return false;
        }
        return true;
    }

    public final boolean b(int n2) {
        try {
            int n3;
            int n4;
            RecordStore recordStore = RecordStore.openRecordStore((String)"record", (boolean)false);
            byte[] byArray = w.b(recordStore.getRecord(n2));
            ByteArrayInputStream byteArrayInputStream = new ByteArrayInputStream(byArray);
            DataInputStream dataInputStream = new DataInputStream(byteArrayInputStream);
            Vector[] vectorArray = new Vector[]{this.d, this.e};
            int n5 = 0;
            while (n5 < vectorArray.length) {
                n4 = dataInputStream.readInt();
                vectorArray[n5].removeAllElements();
                n3 = 0;
                while (n3 < n4) {
                    l l2 = new l(dataInputStream.readInt(), false);
                    l2.a(dataInputStream);
                    vectorArray[n5].addElement(l2);
                    ++n3;
                }
                ++n5;
            }
            a.c(dataInputStream);
            a.e(dataInputStream);
            this.i = dataInputStream.readInt();
            this.g = dataInputStream.readUTF();
            this.f = dataInputStream.readUTF();
            this.h = dataInputStream.readByte();
            n5 = dataInputStream.readInt();
            n4 = dataInputStream.readInt();
            n3 = dataInputStream.readInt();
            int n6 = dataInputStream.readInt();
            int n7 = dataInputStream.readInt();
            byteArrayInputStream.close();
            recordStore.closeRecordStore();
            this.a(n5, n4, n3, n6);
            this.b(4, 0);
            this.A.o = n7;
        }
        catch (Exception exception) {
            return false;
        }
        return true;
    }

    public final void c(int n2, int n3) {
        if (!this.r) {
            this.r = true;
            g g2 = this.A.c(n2);
            if (g2.g != null && g2.g.length > 0) {
                g2.a((int)((byte)n3));
            }
        }
    }

    public final void b() {
        this.A.b();
    }

    public final boolean d(int n2, int n3) {
        this.a(this.A.a(n2, n3), false);
        this.u = false;
        this.g();
        return this.u;
    }

    public final int c() {
        return this.A.c((int)0).C;
    }

    public final void d() {
        this.A.c();
    }

    public final void e() {
        boolean bl = this.p = this.a > 0;
        if (this.b > 0) {
            --this.b;
        }
        if (!this.p && this.b == 0 && this.t.a > 0) {
            this.r = false;
            this.g();
        }
        if (this.c > 0 && !this.q) {
            this.A.b(false);
            this.q = true;
        }
        if (this.c == 0 && this.q) {
            this.A.b(true);
            this.q = false;
        }
        int n2 = 0;
        while (n2 < this.B.length) {
            if (this.B[n2] != null && this.B[n2].b) {
                this.B[n2].a();
            }
            ++n2;
        }
        this.n.b();
    }

    public final void a(Graphics graphics) {
        int n2;
        ad ad2;
        graphics.setClip(0, 0, 176, 220);
        int n3 = 0;
        while (n3 < this.B.length) {
            if (this.B[n3] != null && this.B[n3].b) {
                this.B[n3].a(graphics);
            }
            ++n3;
        }
        if (this.G) {
            ad ad3 = this;
            ad2 = ad3;
            n2 = ad3.H + 1;
        } else {
            ad ad4 = this;
            ad2 = ad4;
            n2 = ad4.H - 1;
        }
        ad2.H = n2;
        this.H = ac.a(this.H, 7);
        if (this.H > 0) {
            n3 = this.H * 3;
            graphics.setColor(0);
            graphics.fillRect(0, 0, 176, n3);
            graphics.fillRect(0, 220 - n3, 176, n3);
        }
        this.n.a(graphics);
        if (this.E > 0) {
            graphics.setColor(0);
            graphics.fillRect(0, 0, 176, 220);
            graphics.setColor(0xFFFFFF);
            n3 = 19 * (this.F.length - 2);
            int n4 = 2;
            while (n4 < this.F.length) {
                ac.a(graphics, this.F[n4], (176 - ac.a(this.F[n4])) / 2, (220 - n3) / 2 + (n4 - 2) * 18, 999);
                ++n4;
            }
            if (--this.E <= 0) {
                --this.a;
                --this.c;
                this.F = null;
            }
        }
    }
}

