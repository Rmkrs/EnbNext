#ifdef _WIN32
#include <windows.h>
#endif
#include <cstring>
#include "Browser.h"
#include "include/capi/cef_render_process_handler_capi.h"
#include "include/capi/cef_v8_capi.h"
namespace {
struct Nothing {};
// No page prints: the browser would open the system's own window for it, over the game. In every frame, before a script of the page runs.
const char* NoPrint="(()=>{const none=()=>{};window.print=none;const run=Document.prototype.execCommand;Document.prototype.execCommand=function(name,...rest){return String(name).toLowerCase()==='print'?false:run.call(this,name,...rest);};})()";
cef_app_t* App(){auto h=new Handler<cef_app_t,Nothing>(std::make_shared<Nothing>());
 h->api.get_render_process_handler=[](cef_app_t* s){auto r=new Handler<cef_render_process_handler_t,Nothing>(reinterpret_cast<Handler<cef_app_t,Nothing>*>(s)->owner);
  r->api.on_context_created=[](cef_render_process_handler_t*,cef_browser_t* b,cef_frame_t* f,cef_v8_context_t* c){Received<cef_browser_t> browser{b};Received<cef_frame_t> frame{f};Received<cef_v8_context_t> context{c};
   Text code(NoPrint),where("about:blank");cef_v8_value_t* value=nullptr;cef_v8_exception_t* fault=nullptr;c->eval(c,&code.value,&where.value,0,&value,&fault);Drop(value);Drop(fault);};return &r->api;};return &h->api;
}
}
#ifdef _WIN32
int WINAPI wWinMain(HINSTANCE instance,HINSTANCE,wchar_t*,int){cef_main_args_t args{};args.instance=instance;
#else
int main(int argc,char** argv){cef_main_args_t args{};args.argc=argc;args.argv=argv;
#endif
 if(strcmp(cef_api_hash(15000,0),CEF_API_HASH_PLATFORM)!=0)return 2;
 return cef_execute_process(&args,App(),nullptr);
}
