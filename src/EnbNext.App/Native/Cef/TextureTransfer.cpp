#include <cstring>
#include <stdexcept>
#include <vector>
#include "Browser.h"
#ifdef _WIN32
#include <d3d11_1.h>
#include <dxgi1_2.h>
#include <wrl/client.h>
using Microsoft::WRL::ComPtr;
#define GL_CALL __stdcall
#else
#define GL_CALL
#endif
namespace {
struct GpuTransfer final:Transfer {
 Resolve resolve;
 void (GL_CALL *get)(unsigned,int*);
 void (GL_CALL *genTextures)(int,unsigned*);
 void (GL_CALL *deleteTextures)(int,const unsigned*);
 void (GL_CALL *bindTexture)(unsigned,unsigned);
 void (GL_CALL *texImage)(unsigned,int,int,int,int,int,unsigned,unsigned,const void*);
 void (GL_CALL *texParameter)(unsigned,unsigned,int);
 void (GL_CALL *texSubImage)(unsigned,int,int,int,int,int,unsigned,unsigned,const void*);
 void (GL_CALL *pixelStore)(unsigned,int);
 void (GL_CALL *bindPixelBuffer)(unsigned,unsigned);
#ifdef _WIN32
 void* display;
 void* (GL_CALL *createImage)(void*,void*,unsigned,void*,const int*);
 unsigned (GL_CALL *destroyImage)(void*,void*);
 void (GL_CALL *imageTarget)(unsigned,void*);
 void (GL_CALL *genBuffers)(int,unsigned*);
 void (GL_CALL *deleteBuffers)(int,const unsigned*);
 void (GL_CALL *bindBuffer)(unsigned,unsigned);
 void (GL_CALL *attach)(unsigned,unsigned,unsigned,unsigned,int);
 unsigned (GL_CALL *check)(unsigned);
 void (GL_CALL *blit)(int,int,int,int,int,int,int,int,unsigned,unsigned);
 void (GL_CALL *finish)();
 void (GL_CALL *disable)(unsigned);
 void (GL_CALL *enable)(unsigned);
 unsigned char (GL_CALL *isEnabled)(unsigned);
 ComPtr<ID3D11Device1> device;
 // CEF's GPU process stays on the card it started on. When presentation has moved to another card, its textures
 // are opened on a device of their own card, read back and uploaded (foreign is that device, kept once found).
 ComPtr<ID3D11Device1> foreign;
 ComPtr<ID3D11DeviceContext> foreignContext;
 ComPtr<ID3D11Texture2D> staging;
 DXGI_FORMAT stagingFormat=DXGI_FORMAT_UNKNOWN;int stagingWidth=0,stagingHeight=0;
 std::vector<unsigned char> pixels;
#endif
 template<class T> T Proc(const char* name){auto p=resolve(name);if(!p)throw std::runtime_error(std::string("Missing public graphics procedure: ")+name);return reinterpret_cast<T>(p);}
 explicit GpuTransfer(Resolve r):resolve(r){
#define P(member,name) member=Proc<decltype(member)>(name)
  P(get,"glGetIntegerv");
  P(genTextures,"glGenTextures");P(deleteTextures,"glDeleteTextures");P(bindTexture,"glBindTexture");P(texImage,"glTexImage2D");P(texParameter,"glTexParameteri");
  P(texSubImage,"glTexSubImage2D");P(pixelStore,"glPixelStorei");P(bindPixelBuffer,"glBindBuffer");
#ifdef _WIN32
  auto current=Proc<void*(GL_CALL*)()>("eglGetCurrentDisplay");display=current();if(!display)throw std::runtime_error("CEF copy requires current EGL context");
  P(createImage,"eglCreateImageKHR");P(destroyImage,"eglDestroyImageKHR");P(imageTarget,"glEGLImageTargetTexture2DOES");
  P(genBuffers,"glGenFramebuffers");P(deleteBuffers,"glDeleteFramebuffers");P(bindBuffer,"glBindFramebuffer");P(attach,"glFramebufferTexture2D");P(check,"glCheckFramebufferStatus");P(blit,"glBlitFramebuffer");P(finish,"glFinish");P(disable,"glDisable");P(enable,"glEnable");P(isEnabled,"glIsEnabled");
  auto queryDisplay=Proc<unsigned(GL_CALL*)(void*,int,intptr_t*)>("eglQueryDisplayAttribEXT");auto queryDevice=Proc<unsigned(GL_CALL*)(void*,int,intptr_t*)>("eglQueryDeviceAttribEXT");intptr_t eglDevice=0,d3d=0;
  if(!queryDisplay(display,0x322c,&eglDevice)||!queryDevice(reinterpret_cast<void*>(eglDevice),0x33a1,&d3d)||!d3d)throw std::runtime_error("ANGLE D3D11 device unavailable");
  if(FAILED(reinterpret_cast<ID3D11Device*>(d3d)->QueryInterface(IID_PPV_ARGS(&device))))throw std::runtime_error("D3D11.1 device unavailable");
#endif
#undef P
 }
 void Release(Frame& f) override{if(f.texture)deleteTextures(1,&f.texture);f={};}
 // The frame's texture with its size, bound; what was bound before is restored by the caller.
 void Bind(Frame& f,int w,int h,int& oldTexture,bool bgra){
  if(f.texture==0||f.width!=w||f.height!=h){if(oldTexture==static_cast<int>(f.texture))oldTexture=0;Release(f);genTextures(1,&f.texture);bindTexture(0x0de1,f.texture);texImage(0x0de1,0,0x8058,w,h,0,0x1908,0x1401,nullptr);texParameter(0x0de1,0x2801,0x2601);texParameter(0x0de1,0x2800,0x2601);texParameter(0x0de1,0x2802,0x812f);texParameter(0x0de1,0x2803,0x812f);f.width=w;f.height=h;}
  // Red and blue change places when a BGRA picture is read.
  bindTexture(0x0de1,f.texture);texParameter(0x0de1,0x8e42,bgra?0x1905:0x1903);texParameter(0x0de1,0x8e44,bgra?0x1903:0x1905);
 }
 void Upload(Frame& f,const void* picture,int w,int h,bool bgra){
  int oldTexture=0,oldUnpack=0,oldRowLength=0,oldAlignment=0;get(0x8069,&oldTexture);get(0x88ef,&oldUnpack);get(0x0cf2,&oldRowLength);get(0x0cf5,&oldAlignment);
  if(oldUnpack)bindPixelBuffer(0x88ec,0);pixelStore(0x0cf2,0);pixelStore(0x0cf5,4);
  Bind(f,w,h,oldTexture,bgra);
  texSubImage(0x0de1,0,0,0,w,h,0x1908,0x1401,picture);
  bindTexture(0x0de1,static_cast<unsigned>(oldTexture));pixelStore(0x0cf2,oldRowLength);pixelStore(0x0cf5,oldAlignment);if(oldUnpack)bindPixelBuffer(0x88ec,static_cast<unsigned>(oldUnpack));
  ++f.serial;
 }
 void Paint(Frame& f,const void* picture,int w,int h) override{if(!picture||w<=0||h<=0)throw std::runtime_error("Invalid browser picture");Upload(f,picture,w,h,true);}
#ifndef _WIN32
 void Copy(Frame&,const cef_accelerated_paint_info_t&) override{throw std::runtime_error("The browser gave a texture that nobody asked for");}
#else
 // The two copy framebuffers, made on the first copy and kept for every later one.
 unsigned fb[2]{};
 void Lose() override{fb[0]=fb[1]=0;}
 ~GpuTransfer() override{if(fb[0])deleteBuffers(2,fb);}
 bool OpenOnAnyAdapter(HANDLE handle,ComPtr<ID3D11Texture2D>& source){
  HMODULE dxgi=LoadLibraryW(L"dxgi.dll"),d3d=LoadLibraryW(L"d3d11.dll");if(!dxgi||!d3d)return false;
  auto createFactory=reinterpret_cast<HRESULT(WINAPI*)(REFIID,void**)>(reinterpret_cast<void*>(GetProcAddress(dxgi,"CreateDXGIFactory1")));
  auto createDevice=reinterpret_cast<PFN_D3D11_CREATE_DEVICE>(reinterpret_cast<void*>(GetProcAddress(d3d,"D3D11CreateDevice")));
  if(!createFactory||!createDevice)return false;
  ComPtr<IDXGIFactory1> factory;if(FAILED(createFactory(IID_PPV_ARGS(&factory))))return false;
  for(UINT i=0;;i++){
   ComPtr<IDXGIAdapter1> adapter;if(FAILED(factory->EnumAdapters1(i,&adapter)))return false;
   DXGI_ADAPTER_DESC1 d{};if(FAILED(adapter->GetDesc1(&d))||(d.Flags&DXGI_ADAPTER_FLAG_SOFTWARE))continue;
   ComPtr<ID3D11Device> created;ComPtr<ID3D11DeviceContext> context;ComPtr<ID3D11Device1> one;
   if(FAILED(createDevice(adapter.Get(),D3D_DRIVER_TYPE_UNKNOWN,nullptr,0,nullptr,0,D3D11_SDK_VERSION,&created,nullptr,&context))||FAILED(created.As(&one)))continue;
   if(SUCCEEDED(one->OpenSharedResource1(handle,IID_PPV_ARGS(&source)))){foreign=one;foreignContext=context;staging.Reset();return true;}
  }
 }
 void CopyAcrossAdapters(Frame& f,const cef_accelerated_paint_info_t& info,int x,int y,int w,int h){
  ComPtr<ID3D11Texture2D> source;
  if(!foreign||FAILED(foreign->OpenSharedResource1(info.shared_texture_handle,IID_PPV_ARGS(&source)))){
   foreign.Reset();foreignContext.Reset();staging.Reset();
   if(!OpenOnAnyAdapter(info.shared_texture_handle,source))throw std::runtime_error("CEF texture cannot be opened on any graphics card");
  }
  D3D11_TEXTURE2D_DESC d{};source->GetDesc(&d);
  if(d.Format!=DXGI_FORMAT_B8G8R8A8_UNORM&&d.Format!=DXGI_FORMAT_R8G8B8A8_UNORM)throw std::runtime_error("Unsupported browser texture format");
  if(!staging||stagingWidth!=w||stagingHeight!=h||stagingFormat!=d.Format){
   staging.Reset();D3D11_TEXTURE2D_DESC s{};s.Width=static_cast<UINT>(w);s.Height=static_cast<UINT>(h);s.MipLevels=1;s.ArraySize=1;s.Format=d.Format;s.SampleDesc.Count=1;s.Usage=D3D11_USAGE_STAGING;s.CPUAccessFlags=D3D11_CPU_ACCESS_READ;
   if(FAILED(foreign->CreateTexture2D(&s,nullptr,&staging)))throw std::runtime_error("Browser readback texture unavailable");
   stagingWidth=w;stagingHeight=h;stagingFormat=d.Format;
  }
  D3D11_BOX box{static_cast<UINT>(x),static_cast<UINT>(y),0,static_cast<UINT>(x+w),static_cast<UINT>(y+h),1};
  foreignContext->CopySubresourceRegion(staging.Get(),0,0,0,0,source.Get(),0,&box);
  D3D11_MAPPED_SUBRESOURCE mapped{};if(FAILED(foreignContext->Map(staging.Get(),0,D3D11_MAP_READ,0,&mapped)))throw std::runtime_error("Browser readback failed");
  pixels.resize(static_cast<size_t>(w)*h*4);bool bgra=d.Format==DXGI_FORMAT_B8G8R8A8_UNORM;
  for(int row=0;row<h;row++){
   auto from=static_cast<const unsigned char*>(mapped.pData)+static_cast<size_t>(row)*mapped.RowPitch;auto to=pixels.data()+static_cast<size_t>(row)*w*4;
   if(!bgra)memcpy(to,from,static_cast<size_t>(w)*4);else for(int i=0;i<w;i++){to[4*i]=from[4*i+2];to[4*i+1]=from[4*i+1];to[4*i+2]=from[4*i];to[4*i+3]=from[4*i+3];}
  }
  foreignContext->Unmap(staging.Get(),0);
  Upload(f,pixels.data(),w,h,false);
 }
 void Copy(Frame& f,const cef_accelerated_paint_info_t& info) override{
  int codedWidth=info.extra.coded_size.width,codedHeight=info.extra.coded_size.height;auto visible=info.extra.visible_rect;int w=visible.width,h=visible.height;if(w<=0||h<=0||visible.x<0||visible.y<0||visible.x+w>codedWidth||visible.y+h>codedHeight)throw std::runtime_error("Invalid accelerated browser extent");
  ComPtr<ID3D11Texture2D> source;
  if(foreign||FAILED(device->OpenSharedResource1(info.shared_texture_handle,IID_PPV_ARGS(&source)))){CopyAcrossAdapters(f,info,visible.x,visible.y,w,h);return;}
  int attrs[]={0x3038};void* image=createImage(display,nullptr,0x3484,source.Get(),attrs);
  if(!image)throw std::runtime_error("EGL browser texture import failed");
  int oldTexture=0,oldRead=0,oldDraw=0;get(0x8069,&oldTexture);get(0x8caa,&oldRead);get(0x8ca6,&oldDraw);bool scissor=isEnabled(0x0c11)!=0;disable(0x0c11);
  unsigned sourceTexture=0;genTextures(1,&sourceTexture);bindTexture(0x0de1,sourceTexture);imageTarget(0x0de1,image);if(!fb[0])genBuffers(2,fb);
  Bind(f,w,h,oldTexture,false);
  bindBuffer(0x8ca8,fb[0]);attach(0x8ca8,0x8ce0,0x0de1,sourceTexture,0);bindBuffer(0x8ca9,fb[1]);attach(0x8ca9,0x8ce0,0x0de1,f.texture,0);
  bool ok=check(0x8ca8)==0x8cd5&&check(0x8ca9)==0x8cd5;
  if(ok){blit(visible.x,visible.y,visible.x+w,visible.y+h,0,0,w,h,0x4000,0x2600);finish();++f.serial;}
  bindBuffer(0x8ca8,oldRead);bindBuffer(0x8ca9,oldDraw);bindTexture(0x0de1,oldTexture);if(scissor)enable(0x0c11);
  deleteTextures(1,&sourceTexture);destroyImage(display,image);
  if(!ok)throw std::runtime_error("Browser GPU copy framebuffer incomplete");
 }
#endif
};
}
std::unique_ptr<Transfer> MakeTransfer(Resolve resolve){return std::make_unique<GpuTransfer>(resolve);}
