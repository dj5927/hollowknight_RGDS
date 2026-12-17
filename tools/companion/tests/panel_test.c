// SPDX-License-Identifier: MIT
#define SILK_PANEL_TEST 1
#include "../native/silk_panel.c"
#include <assert.h>

static void report(int type, int code, int value, long usec)
{
    struct input_event e = {.type = type, .code = code, .value = value, .time = {.tv_sec = 3, .tv_usec = usec}};
    process_event(&e);
}
static void draw_touch(int slot, int id, int x, int y, long when)
{
    report(EV_ABS, ABS_MT_SLOT, slot, when);
    report(EV_ABS, ABS_MT_TRACKING_ID, id, when);
    report(EV_ABS, ABS_MT_POSITION_X, x, when);
    report(EV_ABS, ABS_MT_POSITION_Y, y, when);
    report(EV_SYN, SYN_REPORT, 0, when);
}

int main(void)
{
    int w = 0, h = 0;
    double q[4 + MAX_QUEUE*5];
    SDL_SetHint(SDL_HINT_VIDEODRIVER, "dummy");
    assert(SDL_Init(SDL_INIT_VIDEO) == 0);
    SDL_Window *main = SDL_CreateWindow("game fixture", 0, 0, 128, 128, SDL_WINDOW_HIDDEN);
    assert(main);
    unsetenv("SILKSONG_DUALSCREEN");
    silk_panel_init(main); assert(!silk_panel_open(&w, &h));
    setenv("SILKSONG_DUALSCREEN", "off", 1);
    silk_panel_init(main); assert(!silk_panel_open(&w, &h));
    setenv("SILKSONG_DUALSCREEN", "auto", 1);
    setenv("BANANA_DRM_LEASE_FD", "4", 1);
    silk_panel_init(main); assert(!silk_panel_open(&w, &h));
    unsetenv("BANANA_DRM_LEASE_FD");
    silk_panel_init(main); assert(!silk_panel_open(&w, &h));  // no real paired DSI
    setenv("SILKSONG_PANEL_TEST", "1", 1);
    silk_panel_init(main); assert(silk_panel_open(&w, &h)); assert(w == 64 && h == 64);
    assert(silk_panel_poll(q, sizeof(q)/sizeof(*q)) == 4 && q[3] == 0);
    silk_panel_pump();
    assert(silk_panel_poll(q, sizeof(q)/sizeof(*q)) == 4 && q[3] == 1);
    int generation = q[0];
    unsigned char *frame = calloc((size_t)w*h, 4);
    assert(frame);
    for (int i = 0; i < w*h; i++) {
        frame[i*4] = i < w*h/2 ? 231 : 11;
        frame[i*4+1] = i < w*h/2 ? 37 : 199;
        frame[i*4+2] = i < w*h/2 ? 81 : 124;
        frame[i*4+3] = 255;
    }
    assert(!silk_panel_frame(frame, -1, h));
    assert(silk_panel_frame(frame,w,h));
    assert(p.dirty);
    // Exercise the same conversion used by the hardware when the backend is DRM.
    uint32_t *pixels = calloc((size_t)w*h, 4); assert(pixels);
    buffer b = {.pitch = (uint32_t)w * 4, .map=pixels};
    to_xrgb(&b);
    assert(pixels[0] == 0xff0bc77cu);
    assert(pixels[w*h-1] == 0xffe72551u);
    free(pixels);
    silk_panel_pump(); assert(!p.dirty);
    uint8_t readback[64*64*4];
    assert(SDL_RenderReadPixels(p.renderer, NULL, SDL_PIXELFORMAT_RGBA32, readback, w*4) == 0);
    assert(readback[0] == 11 && readback[1] == 199 && readback[2] == 124);
    assert(readback[(w*h-1)*4] == 231 && readback[(w*h-1)*4+1] == 37);
    // Ordered multi-touch, including a full tap between two Unity frames.
    p.ax = (struct input_absinfo){.minimum=10,.maximum=650};
    p.ay = (struct input_absinfo){.minimum=10,.maximum=490};
    draw_touch(0, 90, 330, 130, 1000);
    draw_touch(1, 91, 490, 370, 2000);
    draw_touch(0, 90, 490, 250, 3000);
    draw_touch(1, -1, 490, 370, 4000);
    draw_touch(0, -1, 490, 250, 5000);
    assert(silk_panel_poll(q, 9) == 9 && q[4] == 90 && q[5] == BEGAN && q[6] == .5 && q[7] == .25);
    assert(silk_panel_poll(q, sizeof(q)/sizeof(*q)) == 24);
    assert(q[4] == 91 && q[5] == BEGAN && q[6] == .75 && q[7] == .75 && q[8] == 3002);
    assert(q[9] == 90 && q[10] == MOVED && q[11] == .75 && q[12] == .5);
    assert(q[14] == 91 && q[15] == ENDED && q[19] == 90 && q[20] == ENDED);
    report(EV_SYN, SYN_DROPPED, 0, 6000);
    report(EV_SYN, SYN_REPORT, 0, 6001);
    assert(silk_panel_poll(q, sizeof(q)/sizeof(*q)) == 4 && q[0] == generation+1);
    // Generation changes discard unfinished gestures rather than allowing stuck finger input.
    for (int i = 0; i < MAX_QUEUE + 1; i++) draw_touch(0, 700, 15+i, 30+i, 7000+i);
    assert(silk_panel_poll(q, sizeof(q)/sizeof(*q)) == 4 && q[0] == generation+2);
    silk_panel_close(); silk_panel_pump();
    assert(silk_panel_poll(q, sizeof(q)/sizeof(*q)) == 4 && q[3] == 0);
    assert(!silk_panel_frame(frame,w,h)); assert(silk_panel_open(&w, &h));
    silk_panel_pump(); assert(silk_panel_poll(q, sizeof(q)/sizeof(*q)) == 4 && q[3] == 1);
    silk_panel_shutdown(); SDL_DestroyWindow(main); SDL_Quit(); free(frame);
    puts("Companion panel tests PASS: launcher gate, lease isolation, two orientations, 2-finger gestures, overflow/reset, suspend/reacquire.");
}
