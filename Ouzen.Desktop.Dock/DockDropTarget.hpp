#pragma once
#include "../Ouzen.Desktop.Core/Common.hpp"
#include <ole2.h>
#include <new>
namespace ouzen::dock_drop {
inline std::vector<wstring> paths(HDROP handle){
    vector<wstring> result;if(!handle)return result;
    auto count=DragQueryFileW(handle,0xffffffff,nullptr,0);
    if(count==0||count>16)return result;
    for(UINT i=0;i<count;++i){
        auto n=DragQueryFileW(handle,i,nullptr,0);
        if(!n||n>=32768){result.clear();return result;}
        wstring path(size_t(n)+1,L'\0');
        if(DragQueryFileW(handle,i,path.data(),n+1)!=n){result.clear();return result;}
        path.resize(n);result.push_back(std::move(path));
    }
    return result;
}
// OLE accepts real Windows Explorer pointer drags. Advertise copy only: the
// source shortcut/file is never moved, opened, deleted or uninstalled.
struct Target final:IDropTarget{
    ULONG refs=1; HWND window; bool supported=false; DWORD offered=0;
    std::function<int(const vector<wstring>&)> accept;
    Target(HWND w,std::function<int(const vector<wstring>&)> callback):window(w),accept(std::move(callback)){}
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID i,void** result)override{
        if(!result)return E_POINTER;*result=nullptr;
        if(i==IID_IUnknown||i==IID_IDropTarget){*result=static_cast<IDropTarget*>(this);AddRef();return S_OK;}
        return E_NOINTERFACE;
    }
    ULONG STDMETHODCALLTYPE AddRef()override{return ++refs;}
    ULONG STDMETHODCALLTYPE Release()override{auto n=--refs;if(!n)delete this;return n;}
    static FORMATETC format(){return {CF_HDROP,nullptr,DVASPECT_CONTENT,-1,TYMED_HGLOBAL};}
    bool inside(POINTL p)const{
        RECT r{};POINT pt{p.x,p.y};return IsWindow(window)&&IsWindowVisible(window)&&GetWindowRect(window,&r)&&PtInRect(&r,pt);
    }
    HRESULT STDMETHODCALLTYPE DragEnter(IDataObject* data,DWORD,POINTL point,DWORD* effect)override{
        if(!effect)return E_POINTER;offered=*effect;auto f=format();
        supported=data&&SUCCEEDED(data->QueryGetData(&f));
        *effect=supported&&(offered&DROPEFFECT_COPY)&&inside(point)?DROPEFFECT_COPY:DROPEFFECT_NONE;return S_OK;
    }
    HRESULT STDMETHODCALLTYPE DragOver(DWORD,POINTL point,DWORD* effect)override{
        if(!effect)return E_POINTER;*effect=supported&&(offered&DROPEFFECT_COPY)&&inside(point)?DROPEFFECT_COPY:DROPEFFECT_NONE;return S_OK;
    }
    HRESULT STDMETHODCALLTYPE DragLeave()override{supported=false;offered=0;return S_OK;}
    HRESULT STDMETHODCALLTYPE Drop(IDataObject* data,DWORD,POINTL point,DWORD* effect)override{
        if(!effect)return E_POINTER;auto allow=*effect;*effect=DROPEFFECT_NONE;
        // A drag is a single gesture. Consume its offer even on cancellation
        // or an invalid point; a later Drop cannot inherit a stale copy offer.
        const bool eligible=supported&&(offered&DROPEFFECT_COPY)&&(allow&DROPEFFECT_COPY);
        supported=false;offered=0;
        if(!data||!eligible||!inside(point))return S_OK;
        auto f=format();STGMEDIUM medium{};
        if(SUCCEEDED(data->GetData(&f,&medium))){
            try{
                auto files=medium.tymed==TYMED_HGLOBAL?paths(reinterpret_cast<HDROP>(medium.hGlobal)):vector<wstring>{};
                if(!files.empty()&&accept&&accept(files)>0)*effect=DROPEFFECT_COPY;
            }catch(...){*effect=DROPEFFECT_NONE;}
            ReleaseStgMedium(&medium);
        }
        return S_OK;
    }
};
inline Target* install(HWND window,std::function<int(const vector<wstring>&)> accept){
    if(FAILED(OleInitialize(nullptr)))return nullptr;
    auto target=new(std::nothrow)Target(window,std::move(accept));if(!target){OleUninitialize();return nullptr;}
    auto result=RegisterDragDrop(window,target);
    if(FAILED(result)){target->Release();OleUninitialize();return nullptr;}return target;
}
inline void remove(Target* target){
    // Revoke both the registration and callback before releasing the panel;
    // an OLE drag may still hold its own reference to the drop target.
    auto window=target->window;target->window=nullptr;target->accept={};
    RevokeDragDrop(window);target->Release();OleUninitialize();
}
}
