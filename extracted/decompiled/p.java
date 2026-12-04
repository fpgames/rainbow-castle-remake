/*
 * Decompiled with CFR 0.152.
 * 
 * Could not load the following classes:
 *  javax.microedition.lcdui.Graphics
 */
import java.util.Vector;
import javax.microedition.lcdui.Graphics;

public final class p
extends u {
    private Vector e = new Vector();
    private Vector f = new Vector();
    private Vector g = new Vector();
    private Vector h = new Vector();
    private y i;
    private z j;
    private String k;
    private int l;
    private int m;
    private int n;
    private int[] o;
    private int[] p;
    private int[] q;

    public p(ad ad2) {
        super(ad2);
        short[][] sArrayArray = new short[4][];
        short[] sArray = new short[7];
        sArray[0] = 72;
        sArray[1] = 5;
        sArray[3] = 1;
        sArray[4] = 1;
        sArray[5] = -1;
        sArray[6] = -1;
        sArrayArray[0] = sArray;
        short[] sArray2 = new short[7];
        sArray2[0] = 54;
        sArray2[1] = 3;
        sArray2[3] = 1;
        sArray2[4] = 1;
        sArray2[5] = -1;
        sArray2[6] = -1;
        sArrayArray[1] = sArray2;
        short[] sArray3 = new short[7];
        sArray3[1] = 1;
        sArray3[5] = -1;
        sArray3[6] = -1;
        sArrayArray[2] = sArray3;
        short[] sArray4 = new short[7];
        sArray4[0] = 40;
        sArray4[1] = 4;
        sArray4[3] = 1;
        sArray4[4] = 1;
        sArray4[5] = -1;
        sArray4[6] = -1;
        sArrayArray[3] = sArray4;
        this.i = new y(new Vector[]{this.e, this.f, this.g, this.h}, sArrayArray);
        this.j = new z(0, 0, "\u65e0", "", 0, null, null);
        this.k = new String("\u5728\u6e38\u620f\u4e2d\u5bf9\u4eba\u7269\u548c\u83dc\u5355\u7684\u64cd\u4f5c\u90fd\u7edf\u4e00\u5982\u4e0b|\\b\u5411\u4e0a\uff1a\\c\u65b9\u5411\u952e\u6216\uff12\u952e|\\b\u5411\u4e0b\uff1a\\c\u65b9\u5411\u952e\u6216\uff15\u952e|\\b\u5411\u5de6\uff1a\\c\u65b9\u5411\u952e\u6216\uff14\u952e|\\b\u5411\u53f3\uff1a\\c\u65b9\u5411\u952e\u6216\uff16\u952e|\\b\u786e\u5b9a\uff1a\\c\u5de6\u8f6f\u952e\u6216\uff11\u952e|\\b\u53d6\u6d88\uff1a\\c\u53f3\u8f6f\u952e\u6216\uff13\u952e||\u8d34\u5fc3\u8bbe\u5b9a|\\b\u5954\u8dd1\uff1a\\c\u53cc\u51fb\u65b9\u5411\u952e\u542f\u52a8\u81ea\u52a8\u884c\u8d70\u6a21\u5f0f\uff0c\u6309\u4e0e\u8fd0\u52a8\u65b9\u5411\u76f8\u53cd\u7684\u952e\u9000\u51fa||\u7b80\u4e50\u4e92\u52a8\u65d7\u4e0b\u5c0f\u7ec4|\uff2e\uff30\uff23\uff0e\uff53\uff54\uff55\uff44\uff49\uff4f|\u503e\u529b\u5236\u4f5c|\uff37\uff37\uff37\uff0e\uff13\uff27\uff2e\uff30\uff23\uff0e\uff23\uff2f\uff2d|\uff37\uff21\uff30\uff0e\uff13\uff27\uff2e\uff30\uff23\uff0e\uff23\uff2f\uff2d");
        this.o = new int[]{120, 30, 60};
        this.p = new int[]{30, 70, 120};
        this.q = new int[]{2, 4, 3};
        ac.a(this.e, new String[]{"\u65b0\u7684\u6545\u4e8b", "\u7ee7\u7eed\u6e38\u620f", "\u64cd\u4f5c\u6307\u5357", "\u58f0\u97f3\u9009\u9879", "\u9000\u51fa\u6e38\u620f"}, null, new int[]{-1, 1, 2, 3, -1});
        ac.a(this.f, new String[]{"\u8bb0\u5f55\u4e00", "\u8bb0\u5f55\u4e8c", "\u8bb0\u5f55\u4e09"}, null, null);
        this.g.addElement(this.j);
        ac.a(this.h, new String[]{"\u5173\u95ed", "\u8f83\u5c0f", "\u4e2d\u7b49", "\u8f83\u5927"}, null, null);
    }

    public final void a(boolean bl) {
        if (bl) {
            a.a("/sprite/39.png", "cloud");
            a.a("/other/3.png", "title");
            ab.a().a("0.mid", -1);
            return;
        }
        ab.a().b();
        a.b("cloud");
        a.b("title");
    }

    public final void a() {
        int n2 = 0;
        while (n2 < this.o.length) {
            int n3 = n2;
            this.o[n3] = this.o[n3] - this.q[n2];
            if (this.o[n2] <= 0) {
                this.o[n2] = 352 + ac.a(10) * 10;
                this.p[n2] = ac.a(10) * 5 + 5 + n2 * 220 / 4;
                this.q[n2] = ac.a(4) + 2;
            }
            ++n2;
        }
        if (this.a.n.a()) {
            n2 = this.i.b();
            int n4 = this.i.a(this.i.a);
            int n5 = this.i.b(this.i.a);
            switch (n4) {
                case 0: {
                    if (n2 != 2) break;
                    if (n5 == 0) {
                        this.a.a(new String[]{"trigger", "0"}, false);
                    }
                    if (n5 == 3) {
                        this.i.a(3, q.c);
                    }
                    if (n5 != 4) break;
                    this.a.a();
                    return;
                }
                case 1: {
                    if (n2 != 2 || this.a.b(n5 + 1)) break;
                    this.a.a(-1, "\u65e0\u6548\u5b58\u6863", null, true);
                    return;
                }
                case 2: {
                    if (n.a(0) && this.n == 0) {
                        this.m = 1;
                        this.n = 3;
                    } else if (n.a(2) && this.n == 0) {
                        this.m = -1;
                        this.n = 3;
                    } else {
                        this.m = 0;
                    }
                    if (this.m != 0) {
                        ++this.n;
                        return;
                    }
                    this.n = 0;
                    return;
                }
                case 3: {
                    if (n2 != 2) break;
                    ab.a().a(n5 * 33);
                    q.c = n5;
                    this.i.b = 1;
                }
            }
        }
    }

    public final void a(Graphics graphics) {
        graphics.setClip(0, 0, 176, 220);
        graphics.setColor(2337791);
        graphics.fillRect(0, 0, 176, 220);
        d d2 = a.a("cloud");
        int n2 = 0;
        while (n2 < this.o.length) {
            d2.a(graphics, this.o[n2] - d2.a(), this.p[n2]);
            ++n2;
        }
        d2 = a.a("title");
        d2.a(graphics, (176 - d2.a()) / 2, -6);
        this.i.a(this, graphics);
    }

    public final boolean a(Graphics graphics, int n2) {
        int n3 = this.i.a(n2);
        if (n3 == 2) {
            ac.a(graphics, 5, 5, 166, 209, 3);
            graphics.setClip(5, 5, 160, 209);
            int n4 = ac.a(graphics, this.k, 5, 5 + this.l * 19 - 2 + 2, 160);
            if (this.n > 3) {
                this.l += this.m;
                if (this.l < 11 - n4) {
                    this.l = 11 - n4;
                }
                if (this.l > 0) {
                    this.l = 0;
                }
                this.n = 1;
            }
            graphics.setClip(0, 0, 176, 220);
            graphics.setColor(0x666666);
            graphics.fillRect(168, 5, 3, 209);
            graphics.setColor(0xAAAAAA);
            int n5 = -this.l * 209 / n4;
            int n6 = 2299 / n4;
            if (Math.abs(n5 + n6 - 209) < 2) {
                n6 = 209 - n5;
            }
            graphics.fillRect(168, 5 + n5, 3, n6);
            return true;
        }
        this.i.f += 46;
        return false;
    }
}

