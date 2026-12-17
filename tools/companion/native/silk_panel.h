#ifndef SILK_PANEL_H
#define SILK_PANEL_H
/* Host-only lifecycle, always on the SDL main thread. */
void silk_panel_init(void *primary_sdl_window);
void silk_panel_pump(void);
void silk_panel_shutdown(void);

/* Managed ABI. A frame is packed RGBA8 with Unity's bottom-left origin.
 * poll returns the number of doubles, zero for invalid output, or -1 when busy. */
int silk_panel_open(int *width, int *height);
int silk_panel_frame(const void *rgba, int width, int height);
int silk_panel_poll(double *output, int capacity);
void silk_panel_close(void);
#endif
