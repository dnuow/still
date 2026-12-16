// Scanline JPEG and non-interlaced PNG path for Linux. The caller owns
// the destination bitmap. Memory beyond it is bounded by row width for
// sequential images (progressive JPEGs also need coefficient storage).
#include <stdint.h>
#include <stdlib.h>
#include <stdio.h>
#include <setjmp.h>
#include <string.h>
#include <jpeglib.h>
#include <png.h>
#include <libexif/exif-data.h>

typedef struct {
    struct jpeg_error_mgr error;
    struct jpeg_decompress_struct jpeg;
    jmp_buf failure;
    png_structp png;
    png_infop info;
    FILE *file;
    unsigned char *row;
    uint64_t *sums;
    unsigned width,height;
} Decoder;

static void jpeg_failure(j_common_ptr c) {
    Decoder *d=(Decoder *)c->err;
    longjmp(d->failure,1);
}

void still_free(Decoder *d) {
    if (!d) return;
    if (d->jpeg.mem) jpeg_destroy_decompress(&d->jpeg);
    if (d->png) png_destroy_read_struct(&d->png,&d->info,NULL);
    if (d->file) fclose(d->file);
    free(d->row);
    free(d->sums);
    free(d);
}

static int orientation(const unsigned char *data,unsigned length) {
    ExifData *exif=exif_data_new_from_data(data,length);
    if (!exif) return 1;
    ExifEntry *entry=exif_content_get_entry(exif->ifd[EXIF_IFD_0],EXIF_TAG_ORIENTATION);
    int value=entry && entry->data && entry->size>=2 ?
        exif_get_short(entry->data,exif_data_get_byte_order(exif)):1;
    exif_data_unref(exif);
    return value;
}

// Return 0 for formats passed back to the normal decoder and -1 for errors.
int still_open(const char *path,Decoder **handle,int *width,int *height,int *angle) {
    Decoder *d=calloc(1,sizeof *d);
    *handle=d;
    if (!d) return -1;
    d->file=fopen(path,"rb");
    unsigned char sig[8];
    if (!d->file || fread(sig,1,8,d->file)!=8) return -1;
    rewind(d->file);
    *angle=1;
    if (sig[0]==255 && sig[1]==216) {
        struct jpeg_decompress_struct *j=&d->jpeg;
        j->err=jpeg_std_error(&d->error);
        d->error.error_exit=jpeg_failure;
        if (setjmp(d->failure)) return -1;
        jpeg_create_decompress(j);
        jpeg_stdio_src(j,d->file);
        jpeg_save_markers(j,JPEG_APP0+1,65535);
        if (jpeg_read_header(j,TRUE)!=JPEG_HEADER_OK) return -1;
        if (j->num_components==4) return 0;
        for (jpeg_saved_marker_ptr m=j->marker_list;m;m=m->next) {
            if (m->data_length>=6 && !memcmp(m->data,"Exif\0\0",6)) {
                *angle=orientation(m->data,m->data_length);
                break;
            }
        }
        d->width=j->image_width;
        d->height=j->image_height;
    } else if (!png_sig_cmp(sig,0,8)) {
        png_structp p=d->png=png_create_read_struct(PNG_LIBPNG_VER_STRING,NULL,NULL,NULL);
        if (!p || setjmp(png_jmpbuf(p))) return -1;
        png_infop info=d->info=png_create_info_struct(p);
        if (!info) return -1;
        png_init_io(p,d->file);
        png_set_user_limits(p,65535,65535);
        png_read_info(p,info);
        d->width=png_get_image_width(p,info);
        d->height=png_get_image_height(p,info);
        if (png_get_interlace_type(p,info)) return 0;
        png_uint_32 len=0;
        png_bytep exif=NULL;
        if (png_get_eXIf_1(p,info,&len,&exif)) *angle=orientation(exif,len);
        png_set_expand(p);
        png_set_strip_16(p);
        png_set_gray_to_rgb(p);
        png_set_filler(p,255,PNG_FILLER_AFTER);
        png_set_bgr(p);
        png_read_update_info(p,info);
        if (png_get_rowbytes(p,info)!=4*d->width) return -1;
    } else return 0;
    if (!d->width || !d->height || (uint64_t)d->width*d->height>135000000) return -1;
    *width=d->width; *height=d->height;
    return 1;
}

int still_read(Decoder *d,unsigned char *dst,int stride,unsigned w,unsigned h) {
    if (!dst || !w || !h || w>d->width || h>d->height || stride<(int)(4*w)) return 0;
    struct jpeg_decompress_struct *j=&d->jpeg;
    unsigned sw=d->width,sh=d->height;
    if (d->png) {
        if (setjmp(png_jmpbuf(d->png))) return 0;
    } else {
        if (setjmp(d->failure)) return 0;
        j->out_color_space=JCS_EXT_BGRA;
        j->scale_denom=8;
        j->scale_num=1;
        while (j->scale_num<8 && (sw*j->scale_num<w*8 || sh*j->scale_num<h*8)) ++j->scale_num;
        if (!jpeg_start_decompress(j) || j->output_components!=4) return 0;
        sw=j->output_width; sh=j->output_height;
        if (sw<w || sh<h) return 0;
    }
    d->row=malloc(4*sw);
    d->sums=calloc(w*5,sizeof(uint64_t));
    if (!d->row || !d->sums) return 0;
    unsigned y=0;
    for (unsigned v=0;v<h;v++) {
        unsigned char *out=dst+(size_t)v*stride;
        memset(d->sums,0,w*5*sizeof(uint64_t));
        unsigned end=(uint64_t)(v+1)*sh/h;
        for (;y<end;y++) {
            if (d->png) png_read_row(d->png,d->row,NULL);
            else if (jpeg_read_scanlines(j,&d->row,1)!=1) return 0;
            if (sw==w && sh==h) {memcpy(out,d->row,4*w);continue;}
            unsigned x=0;
            for (unsigned u=0;u<w;u++) {
                uint64_t *s=d->sums+u*5;
                unsigned right=(uint64_t)(u+1)*sw/w;
                for (;x<right;x++) {
                    unsigned char *p=d->row+4*x;
                    for (int c=0;c<3;c++) s[c]+=p[c]*p[3];
                    s[3]+=p[3]; s[4]++;
                }
            }
        }
        if (sw==w && sh==h) continue;
        for (unsigned u=0;u<w;u++) {
            uint64_t *s=d->sums+u*5;
            for (int c=0;c<3;c++) out[u*4+c]=s[3]?(s[c]+s[3]/2)/s[3]:0;
            out[u*4+3]=(s[3]+s[4]/2)/s[4];
        }
    }
    if (d->png) png_read_end(d->png,NULL);
    else if (!jpeg_finish_decompress(j)) return 0;
    return 1;
}
