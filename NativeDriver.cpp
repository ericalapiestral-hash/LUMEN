// LUMEN native bridge. AMD ADLX SDK interfaces; no game injection.
#include <windows.h>
#include <iostream>
#include <string>
#include <cstdlib>
#include <sstream>
#include <iomanip>
#include <cmath>
#include "SDK/Include/IPerformanceMonitoring.h"
#include "SDK/ADLXHelper/Windows/Cpp/ADLXHelper.h"
#include "SDK/Include/I3DSettings.h"
#include "SDK/Include/IDisplaySettings.h"
#include "SDK/Include/IDisplays.h"
using namespace adlx;
static bool good(ADLX_RESULT r){return ADLX_SUCCEEDED(r);}
static int error(const char* m){std::cout<<"ERROR|"<<m<<"\n";return 2;}
template<class T> static void readBoolean(const char* key,T& p){
 adlx_bool supported=false,enabled=false;
 if(p&&good(p->IsSupported(&supported))&&supported&&good(p->IsEnabled(&enabled)))std::cout<<key<<"|"<<(enabled?1:0)<<"|0|1|1\n";
}
template<class T> static int setBoolean(T& p,int value){
 adlx_bool supported=false,old=false,actual=false;if(!p||!good(p->IsSupported(&supported))||!supported||!good(p->IsEnabled(&old)))return error("Unsupported or unreadable");
 if(value!=0&&value!=1)return error("Invalid value");if(old==(value!=0))return 0;
 if(!good(p->SetEnabled(value!=0))||!good(p->IsEnabled(&actual))||actual!=(value!=0)){p->SetEnabled(old);return error("Driver refused or readback mismatch; restore attempted");}return 0;
}
#define COLOR_READ(KEY,NAME) do { adlx_bool ok=false; ADLX_IntRange range={};adlx_int v=0;if(color&&good(color->Is##NAME##Supported(&ok))&&ok&&good(color->Get##NAME##Range(&range))&&good(color->Get##NAME(&v)))std::cout<<KEY<<"|"<<v<<"|"<<range.minValue<<"|"<<range.maxValue<<"|"<<range.step<<"\n";}while(0)
#define COLOR_SET(KEY,NAME) if(key==KEY){adlx_bool ok=false;ADLX_IntRange range={};adlx_int old=0,actual=0;if(!color||!good(color->Is##NAME##Supported(&ok))||!ok||!good(color->Get##NAME##Range(&range))||!good(color->Get##NAME(&old)))return error("Color control unsupported");if(value<range.minValue||value>range.maxValue||range.step<1||(value-range.minValue)%range.step)return error("Outside supported range");if(!good(color->Set##NAME(value))||!good(color->Get##NAME(&actual))||actual!=value){color->Set##NAME(old);return error("Color readback mismatch; restore attempted");}return 0;}
static std::string fingerprint(const char* prefix,const std::string& input){unsigned long long hash=14695981039346656037ULL;for(unsigned char c:input){hash^=c;hash*=1099511628211ULL;}std::ostringstream s;s<<prefix<<"-"<<std::hex<<std::setfill('0')<<std::setw(16)<<hash;return s.str();}
static std::string gpuIdentity(IADLXGPUPtr& gpu){adlx_int id=0;const char* name=nullptr;if(!gpu||!good(gpu->UniqueId(&id))||!good(gpu->Name(&name))||!name)return "";return fingerprint("gpu",std::to_string(id)+"|"+name);}
static std::string displayIdentity(IADLXDisplayPtr& display){adlx_size id=0;const char* edid=nullptr;if(!display||!good(display->UniqueId(&id))||!good(display->EDID(&edid))||!edid||!*edid)return "";return fingerprint("display",std::to_string(id)+"|"+edid);}
#define METRIC(KEY,NAME,TYPE) do{adlx_bool supported=false;TYPE v=0;if(good(support->IsSupported##NAME(&supported))&&supported&&good(metrics->NAME(&v))&&std::isfinite(static_cast<double>(v)))std::cout<<KEY<<"|"<<v<<"\n";}while(0)
static int readMetrics(IADLXSystem* sys,IADLXGPUPtr& gpu){
 if(!gpu)return error("Single AMD GPU required");
 const char* name=nullptr;adlx_uint total=0;if(good(gpu->Name(&name))&&name)std::cout<<"name|"<<name<<"\n";if(good(gpu->TotalVRAM(&total)))std::cout<<"total|"<<total<<"\n";
 IADLXPerformanceMonitoringServicesPtr perf;IADLXGPUMetricsSupportPtr support;IADLXGPUMetricsPtr metrics;
 if(!good(sys->GetPerformanceMonitoringServices(&perf))||!perf||!good(perf->GetSupportedGPUMetrics(gpu,&support))||!support||!good(perf->GetCurrentGPUMetrics(gpu,&metrics))||!metrics)return error("GPU metrics unavailable");
 METRIC("usage",GPUUsage,adlx_double);METRIC("temp",GPUTemperature,adlx_double);METRIC("hotspot",GPUHotspotTemperature,adlx_double);METRIC("clock",GPUClockSpeed,adlx_int);METRIC("vram",GPUVRAM,adlx_int);METRIC("power",GPUPower,adlx_double);METRIC("fan",GPUFanSpeed,adlx_int);return 0;
}
static int run(ADLXHelper& h,const std::string& key,int value,const std::string& expected){
 auto sys=h.GetSystemServices();if(!sys)return error("No ADLX system service");
 IADLXGPUListPtr gpus;IADLX3DSettingsServicesPtr gfx;IADLXGPUPtr gpu;
 IADLX3DAntiLagPtr anti;IADLX3DChillPtr chill;IADLX3DFrameRateTargetControlPtr frtc;
 IADLXDisplayServicesPtr ds;IADLXDisplayListPtr displays;IADLXDisplayPtr display;IADLXDisplayFreeSyncPtr freesync;IADLXDisplayCustomColorPtr color;
 if(good(sys->GetGPUs(&gpus))&&gpus&&gpus->Size()==1)gpus->At(0,&gpu);
 if(key=="metrics")return readMetrics(sys,gpu);
 if(gpu&&good(sys->Get3DSettingsServices(&gfx))&&gfx){gfx->GetAntiLag(gpu,&anti);gfx->GetChill(gpu,&chill);gfx->GetFrameRateTargetControl(gpu,&frtc);}
 if(good(sys->GetDisplaysServices(&ds))&&ds&&good(ds->GetDisplays(&displays))&&displays&&displays->Size()==1&&good(displays->At(0,&display))){ds->GetFreeSync(display,&freesync);ds->GetCustomColor(display,&color);}
 std::string gi=gpuIdentity(gpu),di=displayIdentity(display);
 if(key=="query"){
  if(!gi.empty())std::cout<<"identity|gpu|"<<gi<<"\n";if(!di.empty())std::cout<<"identity|display|"<<di<<"\n";
  readBoolean("antilag",anti);readBoolean("chill",chill);readBoolean("frtc",frtc);readBoolean("freesync",freesync);
  adlx_bool ok=false; ADLX_IntRange range={};adlx_int v=0;
  if(frtc&&good(frtc->IsSupported(&ok))&&ok&&good(frtc->GetFPSRange(&range))&&good(frtc->GetFPS(&v)))std::cout<<"fps|"<<v<<"|"<<range.minValue<<"|"<<range.maxValue<<"|"<<range.step<<"\n";
  COLOR_READ("brightness",Brightness);COLOR_READ("contrast",Contrast);COLOR_READ("saturation",Saturation);COLOR_READ("hue",Hue);COLOR_READ("temperature",Temperature);return 0;
 }
 bool isDisplay=key=="freesync"||key=="brightness"||key=="contrast"||key=="saturation"||key=="hue"||key=="temperature";std::string identity=isDisplay?di:gi;if(identity.empty()||expected!=identity)return error("Device identity mismatch or unavailable");
 if(key=="antilag")return setBoolean(anti,value);
 if(key=="chill")return setBoolean(chill,value);
 if(key=="frtc")return setBoolean(frtc,value);
 if(key=="freesync")return setBoolean(freesync,value);
 if(key=="fps"){adlx_bool ok=false;ADLX_IntRange range={};adlx_int old=0,actual=0;if(!frtc||!good(frtc->IsSupported(&ok))||!ok||!good(frtc->GetFPSRange(&range))||!good(frtc->GetFPS(&old)))return error("FRTC unsupported");if(value<range.minValue||value>range.maxValue||range.step<1||(value-range.minValue)%range.step)return error("FPS outside supported range");if(!good(frtc->SetFPS(value))||!good(frtc->GetFPS(&actual))||actual!=value){frtc->SetFPS(old);return error("FPS readback mismatch; restore attempted");}return 0;}
 COLOR_SET("brightness",Brightness);COLOR_SET("contrast",Contrast);COLOR_SET("saturation",Saturation);COLOR_SET("hue",Hue);COLOR_SET("temperature",Temperature);return error("Unknown control");
}
int main(int argc,char** argv){
 if(argc==2&&std::string(argv[1])=="--self-test"){std::cout<<"LUMEN_ADLX_1\n";return 0;}
 if(argc!=2&&argc!=4)return error("Invalid arguments");
 SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_SYSTEM32|LOAD_LIBRARY_SEARCH_USER_DIRS);
 std::string key=argv[1];int val=0;if(argc==4){char* end=nullptr;long n=strtol(argv[2],&end,10);if(!end||*end||n<-100000||n>100000)return error("Invalid number");val=(int)n;}else if(key!="query"&&key!="metrics")return error("Missing value");
 ADLXHelper helper;if(!good(helper.Initialize()))return error("ADLX initialization unavailable; compatible AMD driver required");int result=run(helper,key,val,argc==4?argv[3]:"");helper.Terminate();return result;
}
