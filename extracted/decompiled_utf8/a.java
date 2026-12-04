/*
 * Decompiled with CFR 0.152.
 */
import java.io.DataInputStream;
import java.io.DataOutputStream;
import java.io.IOException;
import java.util.Enumeration;
import java.util.Hashtable;
import java.util.Vector;

public final class a {
    private static Hashtable a = new Hashtable();
    private static Hashtable b = new Hashtable();
    private static Hashtable c = new Hashtable();
    private static Hashtable d = new Hashtable();
    private static Hashtable e = new Hashtable();
    private static Hashtable f = new Hashtable(179);
    private static Hashtable g = new Hashtable();
    private static b h = new b();

    public static d a(String string) {
        return (d)a.get(string);
    }

    public static void a(String string, String string2) {
        if (!a.containsKey(string2)) {
            ac.a(string, ac.b(string2));
            a.put(string2, new d(ac.d, ac.e));
            ac.d = null;
        }
    }

    public static void a(String string, String string2, int n2, int n3) {
        if (!a.containsKey(string2)) {
            ac.a(string, ac.b(string2));
            a.put(string2, new d(ac.d, ac.e, n2, n3));
            ac.d = null;
        }
    }

    public static void a(String string, String string2, int n2) {
        if (!a.containsKey(string2)) {
            ac.a(string, ac.b(string2));
            a.put(string2, new d(ac.d, ac.e, n2));
            ac.d = null;
        }
    }

    public static void b(String string) {
        a.remove(string);
    }

    public static ae c(String string) {
        return (ae)b.get(string);
    }

    public static void a(String string, ae ae2) {
        if (!b.containsKey(string)) {
            b.put(string, ae2);
        }
    }

    public static af d(String string) {
        return (af)c.get(string);
    }

    public static void a(String string, af af2) {
        if (!c.containsKey(string)) {
            c.put(string, af2);
        }
    }

    public static k a(int n2) {
        a.h.a = n2;
        return (k)e.get(h);
    }

    public static void a(DataInputStream dataInputStream) {
        e.clear();
        try {
            int n2 = dataInputStream.readInt();
            int n3 = 0;
            while (n3 < n2) {
                int n4 = dataInputStream.readInt();
                String string = ac.a(dataInputStream);
                short[] sArray = ac.d(dataInputStream);
                short[] sArray2 = ac.d(dataInputStream);
                short[] sArray3 = ac.d(dataInputStream);
                short[] sArray4 = ac.d(dataInputStream);
                e.put(new b(n4), new k(string, sArray, sArray2, sArray3, sArray4));
                ++n3;
            }
            return;
        }
        catch (IOException iOException) {
            return;
        }
    }

    public static void b(DataInputStream dataInputStream) {
        f.clear();
        try {
            int n2 = dataInputStream.readInt();
            int n3 = 0;
            while (n3 < n2) {
                int n4 = dataInputStream.readInt();
                b b2 = new b(n4);
                boolean bl = dataInputStream.readBoolean();
                boolean bl2 = dataInputStream.readBoolean();
                Object[] objectArray = ac.b(dataInputStream);
                f.put(b2, new x(n4, bl, bl2, objectArray));
                ++n3;
            }
            return;
        }
        catch (IOException iOException) {
            return;
        }
    }

    public static void a(DataOutputStream dataOutputStream) {
        try {
            Enumeration enumeration = f.elements();
            dataOutputStream.writeInt(f.size());
            while (enumeration.hasMoreElements()) {
                x x2 = (x)enumeration.nextElement();
                dataOutputStream.writeInt(x2.a);
                dataOutputStream.writeBoolean(x2.c);
            }
            return;
        }
        catch (Exception exception) {
            return;
        }
    }

    public static void c(DataInputStream dataInputStream) {
        try {
            int n2 = dataInputStream.readInt();
            int n3 = 0;
            while (n3 < n2) {
                a.h.a = dataInputStream.readInt();
                x x2 = (x)f.get(h);
                ((x)f.get(h)).c = dataInputStream.readBoolean();
                ++n3;
            }
            return;
        }
        catch (Exception exception) {
            return;
        }
    }

    /*
     * Unable to fully structure code
     */
    public static Object[] b(int var0) {
        block2: {
            block3: {
                a.h.a = var0;
                var1_1 = (x)a.f.get(a.h);
                if (var1_1 == null || !var1_1.b && var1_1.c) break block2;
                if (var1_1.b) break block3;
                v0 = var1_1;
                ** GOTO lbl-1000
            }
            v0 = var1_1;
            if (var1_1.c) {
                v1 = false;
            } else lbl-1000:
            // 2 sources

            {
                v1 = true;
            }
            v0.c = v1;
            return var1_1.d;
        }
        return null;
    }

    public static boolean c(int n2) {
        a.h.a = n2;
        x x2 = (x)f.get(h);
        if (x2 != null) {
            return x2.c;
        }
        return false;
    }

    public static z d(int n2) {
        a.h.a = n2;
        return (z)d.get(h);
    }

    public static void a(short[] sArray, Vector vector, int n2) {
        vector.removeAllElements();
        int n3 = 0;
        while (n3 < sArray.length) {
            if (sArray[n3] <= 0) break;
            z z2 = a.d(sArray[n3]);
            a.d(sArray[n3]).j = (byte)n2;
            vector.addElement(z2);
            ++n3;
        }
    }

    public static void d(DataInputStream dataInputStream) {
        d.clear();
        try {
            int n2 = dataInputStream.readInt();
            int n3 = 0;
            while (n3 < n2) {
                int n4 = dataInputStream.readInt();
                byte by = dataInputStream.readByte();
                String string = ac.a(dataInputStream);
                String string2 = ac.a(dataInputStream);
                short s2 = dataInputStream.readShort();
                short[] sArray = ac.d(dataInputStream);
                short[] sArray2 = ac.d(dataInputStream);
                d.put(new b(n4), new z(n4, by, string, string2, s2, sArray, sArray2));
                ++n3;
            }
            return;
        }
        catch (Exception exception) {
            return;
        }
    }

    public static void a(int n2, int n3) {
        a.h.a = n2;
        z z2 = a.d(n2);
        if (!g.containsKey(h) && n3 > 0) {
            z2.h = 0;
            z2.i = 0;
            g.put(new b(n2), z2);
        }
        z2.h = (byte)(z2.h + n3);
        if (z2.h < 1) {
            z2.h = 0;
            g.remove(h);
        }
    }

    public static boolean b(int n2, int n3) {
        a.h.a = n2;
        if (g.containsKey(h)) {
            z z2 = (z)g.get(h);
            if (z2.h >= n3) {
                return true;
            }
        }
        return false;
    }

    public static void b(short[] sArray, Vector vector, int n2) {
        vector.removeAllElements();
        Enumeration enumeration = g.elements();
        block0: while (enumeration.hasMoreElements()) {
            z z2 = (z)enumeration.nextElement();
            int n3 = 0;
            while (n3 < sArray.length) {
                if (z2.b == sArray[n3]) {
                    z2.j = (byte)n2;
                    vector.addElement(z2);
                    continue block0;
                }
                ++n3;
            }
        }
    }

    public static void b(DataOutputStream dataOutputStream) {
        try {
            dataOutputStream.writeInt(g.size());
            Enumeration enumeration = g.elements();
            while (enumeration.hasMoreElements()) {
                z z2 = (z)enumeration.nextElement();
                dataOutputStream.writeInt(z2.a);
                dataOutputStream.writeByte(z2.h);
                dataOutputStream.writeByte(z2.i);
            }
            return;
        }
        catch (Exception exception) {
            return;
        }
    }

    public static void e(DataInputStream dataInputStream) {
        g.clear();
        try {
            int n2 = dataInputStream.readInt();
            int n3 = 0;
            while (n3 < n2) {
                z z2 = a.d(dataInputStream.readInt());
                a.d(dataInputStream.readInt()).h = dataInputStream.readByte();
                z2.i = dataInputStream.readByte();
                g.put(new b(z2.a), z2);
                ++n3;
            }
            return;
        }
        catch (Exception exception) {
            return;
        }
    }

    public static void a() {
        a.clear();
        b.clear();
        c.clear();
        d.clear();
        e.clear();
        f.clear();
        g.clear();
    }
}

