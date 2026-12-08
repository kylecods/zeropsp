#include <stdint.h>

typedef struct SceCtrlData
{
    uint32_t TimeStamp;
    uint32_t Buttons;
    uint8_t Lx;
    uint8_t Ly;
    uint8_t Rsrv[6];
} SceCtrlData;

extern int sceDisplaySetMode(int mode, int width, int height);
extern int sceDisplaySetFrameBuf(void *topaddr, int bufferwidth, int pixelformat, int sync);
extern int sceDisplayWaitVblankStart(void);
extern int sceCtrlSetSamplingCycle(int cycle);
extern int sceCtrlSetSamplingMode(int mode);
extern int sceCtrlPeekBufferPositive(SceCtrlData *pad_data, int count);
extern int sceIoWrite(int fd, const void *data, int size);
extern void sceKernelExitGame(void);

#define PSP_CTRL_START 0x00000008u
#define SCREEN_W 480
#define SCREEN_H 272
#define STRIDE 512

static void fill_rect(uint32_t *fb, int x0, int y0, int w, int h, uint32_t color)
{
    for (int y = y0; y < y0 + h; y++)
    {
        if (y < 0 || y >= SCREEN_H)
        {
            continue;
        }
        uint32_t *row = fb + (y * STRIDE);
        for (int x = x0; x < x0 + w; x++)
        {
            if (x >= 0 && x < SCREEN_W)
            {
                row[x] = color;
            }
        }
    }
}

/* Minimal clean-room 5x7 bitmap glyphs (5 bits wide, MSB on left, 7 rows). */
static void get_glyph(char c, uint8_t rows[7])
{
    for (int i = 0; i < 7; i++)
    {
        rows[i] = 0;
    }

    switch (c)
    {
        case 'A': rows[0]=0x0E; rows[1]=0x11; rows[2]=0x11; rows[3]=0x1F; rows[4]=0x11; rows[5]=0x11; rows[6]=0x11; break;
        case 'B': rows[0]=0x1E; rows[1]=0x11; rows[2]=0x11; rows[3]=0x1E; rows[4]=0x11; rows[5]=0x11; rows[6]=0x1E; break;
        case 'C': rows[0]=0x0E; rows[1]=0x11; rows[2]=0x10; rows[3]=0x10; rows[4]=0x10; rows[5]=0x11; rows[6]=0x0E; break;
        case 'D': rows[0]=0x1C; rows[1]=0x12; rows[2]=0x11; rows[3]=0x11; rows[4]=0x11; rows[5]=0x12; rows[6]=0x1C; break;
        case 'E': rows[0]=0x1F; rows[1]=0x10; rows[2]=0x10; rows[3]=0x1E; rows[4]=0x10; rows[5]=0x10; rows[6]=0x1F; break;
        case 'F': rows[0]=0x1F; rows[1]=0x10; rows[2]=0x10; rows[3]=0x1E; rows[4]=0x10; rows[5]=0x10; rows[6]=0x10; break;
        case 'G': rows[0]=0x0E; rows[1]=0x11; rows[2]=0x10; rows[3]=0x17; rows[4]=0x11; rows[5]=0x11; rows[6]=0x0F; break;
        case 'H': rows[0]=0x11; rows[1]=0x11; rows[2]=0x11; rows[3]=0x1F; rows[4]=0x11; rows[5]=0x11; rows[6]=0x11; break;
        case 'I': rows[0]=0x0E; rows[1]=0x04; rows[2]=0x04; rows[3]=0x04; rows[4]=0x04; rows[5]=0x04; rows[6]=0x0E; break;
        case 'K': rows[0]=0x11; rows[1]=0x12; rows[2]=0x14; rows[3]=0x18; rows[4]=0x14; rows[5]=0x12; rows[6]=0x11; break;
        case 'L': rows[0]=0x10; rows[1]=0x10; rows[2]=0x10; rows[3]=0x10; rows[4]=0x10; rows[5]=0x10; rows[6]=0x1F; break;
        case 'M': rows[0]=0x11; rows[1]=0x1B; rows[2]=0x15; rows[3]=0x15; rows[4]=0x11; rows[5]=0x11; rows[6]=0x11; break;
        case 'N': rows[0]=0x11; rows[1]=0x19; rows[2]=0x15; rows[3]=0x13; rows[4]=0x11; rows[5]=0x11; rows[6]=0x11; break;
        case 'O': rows[0]=0x0E; rows[1]=0x11; rows[2]=0x11; rows[3]=0x11; rows[4]=0x11; rows[5]=0x11; rows[6]=0x0E; break;
        case 'P': rows[0]=0x1E; rows[1]=0x11; rows[2]=0x11; rows[3]=0x1E; rows[4]=0x10; rows[5]=0x10; rows[6]=0x10; break;
        case 'R': rows[0]=0x1E; rows[1]=0x11; rows[2]=0x11; rows[3]=0x1E; rows[4]=0x14; rows[5]=0x12; rows[6]=0x11; break;
        case 'S': rows[0]=0x0F; rows[1]=0x10; rows[2]=0x10; rows[3]=0x0E; rows[4]=0x01; rows[5]=0x01; rows[6]=0x1E; break;
        case 'T': rows[0]=0x1F; rows[1]=0x04; rows[2]=0x04; rows[3]=0x04; rows[4]=0x04; rows[5]=0x04; rows[6]=0x04; break;
        case 'U': rows[0]=0x11; rows[1]=0x11; rows[2]=0x11; rows[3]=0x11; rows[4]=0x11; rows[5]=0x11; rows[6]=0x0E; break;
        case 'V': rows[0]=0x11; rows[1]=0x11; rows[2]=0x11; rows[3]=0x11; rows[4]=0x11; rows[5]=0x0A; rows[6]=0x04; break;
        case 'W': rows[0]=0x11; rows[1]=0x11; rows[2]=0x11; rows[3]=0x15; rows[4]=0x15; rows[5]=0x1B; rows[6]=0x11; break;
        case 'X': rows[0]=0x11; rows[1]=0x11; rows[2]=0x0A; rows[3]=0x04; rows[4]=0x0A; rows[5]=0x11; rows[6]=0x11; break;
        case 'Y': rows[0]=0x11; rows[1]=0x11; rows[2]=0x0A; rows[3]=0x04; rows[4]=0x04; rows[5]=0x04; rows[6]=0x04; break;
        case 'Z': rows[0]=0x1F; rows[1]=0x01; rows[2]=0x02; rows[3]=0x04; rows[4]=0x08; rows[5]=0x10; rows[6]=0x1F; break;
        case '0': rows[0]=0x0E; rows[1]=0x11; rows[2]=0x13; rows[3]=0x15; rows[4]=0x19; rows[5]=0x11; rows[6]=0x0E; break;
        case '1': rows[0]=0x04; rows[1]=0x0C; rows[2]=0x04; rows[3]=0x04; rows[4]=0x04; rows[5]=0x04; rows[6]=0x0E; break;
        case '2': rows[0]=0x0E; rows[1]=0x11; rows[2]=0x01; rows[3]=0x02; rows[4]=0x04; rows[5]=0x08; rows[6]=0x1F; break;
        case '3': rows[0]=0x1E; rows[1]=0x01; rows[2]=0x01; rows[3]=0x0E; rows[4]=0x01; rows[5]=0x01; rows[6]=0x1E; break;
        case '4': rows[0]=0x02; rows[1]=0x06; rows[2]=0x0A; rows[3]=0x12; rows[4]=0x1F; rows[5]=0x02; rows[6]=0x02; break;
        case '5': rows[0]=0x1F; rows[1]=0x10; rows[2]=0x1E; rows[3]=0x01; rows[4]=0x01; rows[5]=0x11; rows[6]=0x0E; break;
        case '6': rows[0]=0x06; rows[1]=0x08; rows[2]=0x10; rows[3]=0x1E; rows[4]=0x11; rows[5]=0x11; rows[6]=0x0E; break;
        case '7': rows[0]=0x1F; rows[1]=0x01; rows[2]=0x02; rows[3]=0x04; rows[4]=0x08; rows[5]=0x08; rows[6]=0x08; break;
        case '8': rows[0]=0x0E; rows[1]=0x11; rows[2]=0x11; rows[3]=0x0E; rows[4]=0x11; rows[5]=0x11; rows[6]=0x0E; break;
        case '9': rows[0]=0x0E; rows[1]=0x11; rows[2]=0x11; rows[3]=0x0F; rows[4]=0x01; rows[5]=0x02; rows[6]=0x0C; break;
        case '.': rows[5]=0x0C; rows[6]=0x0C; break;
        case ':': rows[1]=0x04; rows[2]=0x04; rows[4]=0x04; rows[5]=0x04; break;
        case '-': rows[3]=0x1F; break;
        case '+': rows[1]=0x04; rows[2]=0x04; rows[3]=0x1F; rows[4]=0x04; rows[5]=0x04; break;
        case '!': rows[0]=0x04; rows[1]=0x04; rows[2]=0x04; rows[3]=0x04; rows[4]=0x04; rows[6]=0x04; break;
        default: break;
    }
}

static void draw_text(uint32_t *fb, int x, int y, int scale, uint32_t color, const char *text)
{
    int cx = x;
    while (*text != '\0')
    {
        uint8_t rows[7];
        get_glyph(*text, rows);
        for (int r = 0; r < 7; r++)
        {
            uint8_t bits = rows[r];
            for (int c = 0; c < 5; c++)
            {
                if ((bits & (1u << (4 - c))) != 0u)
                {
                    fill_rect(fb, cx + (c * scale), y + (r * scale), scale, scale, color);
                }
            }
        }
        cx += 6 * scale;
        text++;
    }
}

static void format_u32(uint32_t value, char *buf)
{
    char tmp[12];
    int n = 0;
    if (value == 0u)
    {
        tmp[n++] = '0';
    }
    else
    {
        while (value > 0u)
        {
            tmp[n++] = (char)('0' + (value % 10u));
            value /= 10u;
        }
    }
    for (int i = 0; i < n; i++)
    {
        buf[i] = tmp[n - 1 - i];
    }
    buf[n] = '\0';
}

void Program_Main(void)
{
    static const char banner[] = "ZeroPsp.Sdk PspSmokeTest booted OK!\n";
    sceIoWrite(1, banner, (int)(sizeof(banner) - 1u));

    sceDisplaySetMode(0, SCREEN_W, SCREEN_H);
    sceDisplaySetFrameBuf((void *)0x04000000u, STRIDE, 3 /* RGBA8888 */, 1);
    sceCtrlSetSamplingCycle(0);
    sceCtrlSetSamplingMode(1);

    uint32_t *fb = (uint32_t *)0x44000000u; /* Uncached VRAM */
    uint32_t frame = 0u;
    SceCtrlData pad;
    char frame_buf[16];

    for (;;)
    {
        /* Background (deep navy) */
        fill_rect(fb, 0, 0, SCREEN_W, SCREEN_H, 0xFF3A1A0Cu);

        /* Header bar */
        fill_rect(fb, 16, 16, 448, 44, 0xFF884418u);
        draw_text(fb, 28, 30, 2, 0xFFFFFFFFu, "ZEROPSP.SDK - HELLO PSP!");

        /* Status panel */
        fill_rect(fb, 16, 76, 448, 124, 0xFF24140Au);
        draw_text(fb, 28, 92, 2, 0xFF55FF77u, "PRX + NID STUBS + DISPLAY OK");
        draw_text(fb, 28, 126, 2, 0xFF00D7FFu, "FRAME:");
        format_u32(frame, frame_buf);
        draw_text(fb, 112, 126, 2, 0xFFFFFFFFu, frame_buf);

        /* Animated horizontal indicator bar */
        fill_rect(fb, 28, 164, 424, 18, 0xFF443322u);
        int bar_x = 28 + (int)((frame * 4u) % 364u);
        fill_rect(fb, bar_x, 164, 60, 18, 0xFF00D7FFu);

        /* Footer */
        draw_text(fb, 28, 224, 2, 0xFFCCCCCCu, "PRESS START TO EXIT");

        sceDisplayWaitVblankStart();

        pad.Buttons = 0u;
        sceCtrlPeekBufferPositive(&pad, 1);
        if ((pad.Buttons & PSP_CTRL_START) != 0u)
        {
            break;
        }

        frame++;
    }

    sceKernelExitGame();
}
