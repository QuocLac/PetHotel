export function mountSupportChat(root, options = {}) {
    if (!root || root.dataset.chatMounted === 'true') return () => {};
    root.dataset.chatMounted = 'true';
    const base = '/SupportChat/' + root.dataset.ticket;
    const form = root.querySelector('[data-chat-form]');
    const token = form.querySelector('input[name=__RequestVerificationToken]').value;
    const textarea = form.querySelector('textarea');
    const photo = form.querySelector('input[type=file]');
    const attach = form.querySelector('[data-chat-attach]');
    let selectedPhoto = options.initialPhoto ?? null;
    let localFirst = typeof options.localFirst==='string' ? options.localFirst : null;
    const preview = root.querySelector('[data-chat-preview]');
    const related = root.querySelector('[data-chat-reviews]');
    let previewUrl;
    const send = form.querySelector('button[type=submit]');
    const list = root.querySelector('[data-chat-list]');
    const scroll = root.querySelector('[data-chat-scroll]');
    const status = root.querySelector('[data-chat-status]');
    const older = root.querySelector('[data-chat-older]');
    const empty = root.querySelector('[data-chat-empty]');
    const error = root.querySelector('[data-chat-error]');
    const receipt = root.querySelector('[data-chat-receipt]');
    const presence = root.querySelector('[data-chat-presence]'); let lastTyping=0;
    const share = root.querySelector('[data-chat-share]');
    const shareButton = root.querySelector('[data-chat-share-button]');
    const seen = new Map();
    let first = 0, last = 0, otherRead = 0, myRead = 0, canSend = false, busy = false, stopped = false, stream, poll, pending, marking = false;
    const visible = () => !document.hidden && root.isConnected && root.getClientRects().length > 0;
    const nearEnd = () => scroll.scrollHeight - scroll.scrollTop - scroll.clientHeight < 80;
    const showError = value => { error.textContent = value; error.hidden = !value; };
    const composer = () => {
        if (textarea) textarea.disabled = !canSend || busy;
        if (photo) photo.disabled = !canSend || busy;
        if (attach) attach.disabled = !canSend || busy;
        if (send) send.disabled = !canSend || busy || (!textarea.value.trim() && !selectedPhoto);
        if (shareButton) shareButton.disabled = !canSend || busy;
    };
    function closeAccess() {
        stopped = true; canSend = false; stream?.close(); clearTimeout(poll);
        list.replaceChildren(); seen.clear(); empty.hidden = true;
        related.replaceChildren(); related.hidden = true; if (textarea) textarea.value=''; if(photo)photo.value=''; selectedPhoto=null; showPreview(); pending=null;
        scroll.querySelectorAll('.mp-assistant-exchange,.mp-live-divider').forEach(node=>node.remove());
        status.textContent = 'Không còn quyền truy cập'; receipt.textContent = ''; presence.textContent=''; composer();
        root.dispatchEvent(new CustomEvent('mypet:chat-state',{detail:{status:'REVOKED',label:status.textContent}}));
    }
    function state(data) {
        const labels = { OPEN:'Đang chờ tiếp nhận', IN_PROGRESS:'Đang được hỗ trợ', RESOLVED:'Đã xử lý', CLOSED:'Đã đóng' };
        status.textContent = labels[data.status] ?? 'Đã kết nối';
        root.dispatchEvent(new CustomEvent('mypet:chat-state',{detail:{status:data.status,label:status.textContent}}));
        const peer = root.dataset.role === 'CUSTOMER' ? 'Nhân viên MyPet' : 'Khách hàng';
        const presenceText=data.peerTyping?peer+' đang nhập…':data.peerActive?peer+' đang mở hội thoại':'';
        if(presence.textContent!==presenceText)presence.textContent=presenceText;
        canSend = !!data.canSend; myRead = Math.max(myRead, data.myRead || 0); otherRead = data.otherRead || 0;
        composer();
        related.replaceChildren();
        for (const review of data.reviews ?? []) {
            const link = document.createElement('a');
            const role = root.dataset.role;
            const kind = review.kind.toLowerCase() === 'stay' ? 'Lưu trú' : 'Spa & Grooming';
            const label = kind + ' · ' + review.rating + '/5' + (review.withdrawn ? ' · Đã thu hồi' : '');
            if (role === 'CUSTOMER' || role === 'ADMIN') {
                link.href = '/' + (role === 'CUSTOMER' ? 'Customer' : 'Admin') + '/Reviews/' + review.kind.toLowerCase() + '/' + review.sourceId;
                link.textContent = label;
                related.append(link);
            } else {
                const item = document.createElement('span'); item.textContent = label; related.append(item);
            }
        }
        related.hidden = !related.childElementCount;
        const mine = [...seen.values()].filter(m => m.mine && m.role !== 'AI_CONTEXT').sort((a,b)=>b.id-a.id)[0];
        receipt.textContent = mine ? (mine.id <= otherRead ? 'Tin nhắn gần nhất đã được đọc' : 'Tin nhắn gần nhất đã gửi') : '';
    }
    function render(data, mode) {
        if(stopped)return;
        const follow = nearEnd() || !last;
        const previousHeight = scroll.scrollHeight;
        for (const m of data.messages ?? []) {
            if (seen.has(m.id)) continue;
            seen.set(m.id,m);
            // A new conversation's first customer message is already visible in the
            // local AI transcript. Keep the real ID for cursors, but do not echo it.
            if(localFirst!==null&&mode==='initial'){
                const duplicate=m.mine&&m.role==='CUSTOMER'&&m.body===localFirst&&!m.hasImage;
                localFirst=null;
                if(duplicate){first=first?Math.min(first,m.id):m.id;last=Math.max(last,m.id);continue;}
            }
            const item = document.createElement('li'); item.dataset.id = String(m.id);
            item.className = 'sp-chat-item' + (m.mine ? ' is-mine' : '') + (m.role === 'AI_CONTEXT' ? ' is-ai' : '');
            const meta = document.createElement('p'); meta.className = 'sp-chat-meta';
            const name = m.role === 'AI_CONTEXT' ? 'Đoạn hỏi đáp với Mây do khách chia sẻ' : m.mine ? 'Bạn' : m.role === 'STAFF' ? 'Nhân viên MyPet' : 'Khách hàng';
            const rawTime = m.createdAtUtc; const date = new Date(rawTime.endsWith('Z') || /[+-]\d\d:\d\d$/.test(rawTime) ? rawTime : rawTime + 'Z');
            meta.textContent = name + ' · ' + date.toLocaleString('vi-VN',{timeZone:'Asia/Ho_Chi_Minh',hour:'2-digit',minute:'2-digit',day:'2-digit',month:'2-digit'});
            const bubble = document.createElement('p'); bubble.className = 'sp-chat-bubble'; bubble.textContent = m.body;
            item.append(meta,bubble);
            if (m.hasImage) {
                const link=document.createElement('a'); link.href=base+'/Photo/'+m.id+'?thumb=false'; link.className='sp-chat-photo'; link.target='_blank'; link.rel='noopener noreferrer';
                const img=document.createElement('img'); img.src=base+'/Photo/'+m.id+'?thumb=true'; img.alt='Ảnh đính kèm trong hội thoại'; img.loading='lazy';
                link.append(img); item.append(link);
            }
            const next = [...list.children].find(x => Number(x.dataset.id) > m.id);
            list.insertBefore(item,next ?? null);
            first = first ? Math.min(first,m.id) : m.id; last = Math.max(last,m.id);
        }
        empty.hidden = seen.size > 0;
        if (mode !== 'new') older.hidden = !data.hasOlder;
        if (mode === 'older') scroll.scrollTop += scroll.scrollHeight - previousHeight;
        else if (follow) scroll.scrollTop = scroll.scrollHeight;
        state(data); markRead();
    }
    async function post(action, fields) {
        const body = Object.values(fields).some(x => x instanceof File) ? new FormData() : new URLSearchParams();
        body.append('__RequestVerificationToken',token);
        for(const [key,value] of Object.entries(fields)) body.append(key,value);
        return fetch(base + '/' + action,{method:'POST',body,credentials:'same-origin',headers:{Accept:'application/json'}});
    }
    async function markRead() {
        if (marking || root.dataset.role === 'ADMIN' || !visible() || !nearEnd() || !last || last <= myRead || stopped) return;
        marking = true;
        try { const id = last; const result = await post('Read',{messageId:String(id)}); if (result.ok) myRead = Math.max(myRead,id); else if ([401,403,404].includes(result.status)) closeAccess(); }
        catch {} finally { marking = false; }
    }
    async function load(mode='new') {
        const query = mode==='older' ? '?before='+first : mode==='initial' ? '' : '?after='+last;
        const response = await fetch(base+query,{cache:'no-store',credentials:'same-origin',headers:{Accept:'application/json'}});
        if ([401,403,404].includes(response.status)) { closeAccess(); return; }
        if(response.redirected){closeAccess();return;}
        if (!response.ok) throw Error('connection');
        render(await response.json(),mode);
    }
    function fallback() {
        stream?.close(); clearTimeout(poll);
        if(stopped || !visible()) return;
        poll=setTimeout(async()=>{try{await load();connect();}catch{status.textContent='Đang kết nối lại…';fallback();}},5000);
    }
    function connect() {
        if(stopped || !visible()) return;
        stream?.close();
        if(!window.EventSource){fallback();return;}
        stream = new EventSource(base+'/Events?after='+last);
        stream.addEventListener('snapshot',event=>{try{render(JSON.parse(event.data),'new');}catch{fallback();}});
        stream.addEventListener('revoked',closeAccess);
        stream.onerror=()=>{status.textContent='Đang kết nối lại…';fallback();};
    }
    older.addEventListener('click',async()=>{older.disabled=true;try{await load('older');}catch{showError('Chưa tải được tin nhắn trước. Hãy thử lại.');}finally{older.disabled=false;}});
    scroll.addEventListener('scroll',markRead,{passive:true});
    function showPreview() {
        if(!preview)return;
        if(previewUrl) URL.revokeObjectURL(previewUrl);
        preview.replaceChildren(); preview.hidden=true; previewUrl=null;
        const file=selectedPhoto;
        if(!file)return;
        previewUrl=URL.createObjectURL(file);
        const img=document.createElement('img'); img.src=previewUrl; img.alt='Xem trước ảnh';
        const label=document.createElement('span'); label.className='sp-chat-file-name'; label.textContent=file.name||'Ảnh đính kèm';
        const clear=document.createElement('button'); clear.type='button'; clear.className='sp-chat-clear'; clear.textContent='×'; clear.setAttribute('aria-label','Bỏ ảnh đính kèm');
        clear.addEventListener('click',()=>{if(busy)return;photo.value='';selectedPhoto=null;pending=null;showPreview();composer();});
        preview.append(img,label,clear);preview.hidden=false;
    }
    function choosePhoto(file) {
        if(!canSend||busy||!file)return;
        if(!['image/jpeg','image/png','image/webp'].includes(file.type)||file.size<=0||file.size>2097152) {
            showError('Chọn một ảnh JPG, PNG hoặc WebP tối đa 2 MB.');
            return;
        }
        pending=null;selectedPhoto=file;showError('');showPreview();composer();
        textarea?.focus({preventScroll:true});
    }
    attach?.addEventListener('click',()=>{if(canSend&&!busy)photo?.click();});
    photo?.addEventListener('change',()=>{
        choosePhoto(photo.files[0]);photo.value='';
    });
    textarea?.addEventListener('paste',event=>{
        const images=Array.from(event.clipboardData?.items??[]).filter(item=>item.kind==='file'&&item.type.startsWith('image/'));
        if(!images.length)return;
        event.preventDefault();
        if(images.length!==1){showError('Mỗi tin nhắn hỗ trợ một ảnh.');return;}
        choosePhoto(images[0].getAsFile());
    });
    function hasFiles(event){return Array.from(event.dataTransfer?.types??[]).includes('Files');}
    root.addEventListener('dragover',event=>{
        if(!hasFiles(event))return;
        event.preventDefault();
        event.dataTransfer.dropEffect=canSend&&!busy?'copy':'none';
        if(canSend&&!busy)root.classList.add('sp-chat-dragging');
    });
    root.addEventListener('dragleave',event=>{if(!(event.relatedTarget instanceof Node)||!root.contains(event.relatedTarget))root.classList.remove('sp-chat-dragging');});
    root.addEventListener('drop',event=>{
        if(!hasFiles(event))return;
        event.preventDefault();root.classList.remove('sp-chat-dragging');
        if(!canSend||busy)return;
        const files=Array.from(event.dataTransfer.files);
        if(files.length!==1){showError('Mỗi tin nhắn hỗ trợ một ảnh.');return;}
        choosePhoto(files[0]);
    });
    textarea?.addEventListener('input',()=>{ if(pending && textarea.value.trim()!==pending.body)pending=null;composer(); if(canSend&&!document.hidden&&Date.now()-lastTyping>4500){lastTyping=Date.now();post('Typing',{typing:'true'}).catch(()=>{});} });
    textarea?.addEventListener('keydown',e=>{if(e.key==='Enter'&&!e.shiftKey&&!e.isComposing&&e.keyCode!==229){e.preventDefault();if(!send.disabled)form.requestSubmit();}});
    form.addEventListener('submit',async e=>{
        e.preventDefault(); if(!textarea||!canSend||busy)return;
        const body=textarea.value.trim(), file=selectedPhoto; if(!body&&!file)return;
        if(!pending||pending.body!==body||pending.file!==file)pending={id:crypto.randomUUID(),body,file};
        busy=true;composer();showError('');
        try{const fields={clientId:pending.id,body:pending.body}; if(pending.file)fields.photo=pending.file;
            const response=await post('Send',fields);
            if(response.redirected||[401,403,404].includes(response.status)){closeAccess();return;}
            if(!response.ok||response.redirected)throw Error(response.status===409?'Yêu cầu đã thay đổi. Hãy tải lại trước khi gửi.':'Chưa xác nhận được tin nhắn. Bạn có thể thử gửi lại.');
            textarea.value='';if(photo)photo.value='';selectedPhoto=null;pending=null;showPreview();post('Typing',{typing:'false'}).catch(()=>{});
            try{await load();}catch{status.textContent='Đã gửi · đang đồng bộ';fallback();}
        }catch(e){showError(e.message||'Kết nối gián đoạn. Nội dung chưa gửi vẫn được giữ.');}
        finally{busy=false;composer();}
    });
    const transferKey = 'mypet-assistant-handoff:' + root.dataset.ticket.toLowerCase();
    function transferTokens(){try{return JSON.parse(sessionStorage.getItem(transferKey)||'[]').filter(x=>typeof x==='string').slice(-3);}catch{return [];}}
    if(share && transferTokens().length)share.hidden=false;
    shareButton?.addEventListener('click',async()=>{
        if(!canSend||busy)return;busy=true;composer();showError('');
        let remaining=transferTokens();
        try{while(remaining.length){const response=await post('ShareAssistant',{token:remaining[0],consent:'true'});
            if(response.redirected||[401,403,404].includes(response.status)){closeAccess();return;}
            if(!response.ok)throw Error('Chưa chia sẻ được đoạn hỏi đáp; có thể phiên đã hết hạn.');
            remaining.shift();try{if(remaining.length)sessionStorage.setItem(transferKey,JSON.stringify(remaining));else sessionStorage.removeItem(transferKey);}catch{}}
            share.hidden=true;await load();
        }catch(e){showError(e.message);}finally{busy=false;composer();}
    });
    const visibility = () => {
        if (!visible()) { stream?.close(); clearTimeout(poll); }
        else if (!stopped) { load(last ? 'new' : 'initial').then(connect).catch(fallback); }
    };
    const dispose = () => {
        stopped = true; stream?.close(); clearTimeout(poll);
        if (previewUrl) URL.revokeObjectURL(previewUrl);
        document.removeEventListener('visibilitychange', visibility);
        root.removeEventListener('mypet:chat-visibility', visibility);
        window.removeEventListener('pagehide', dispose);
        delete root.dataset.chatMounted;
    };
    document.addEventListener('visibilitychange', visibility);
    root.addEventListener('mypet:chat-visibility', visibility);
    window.addEventListener('pagehide', dispose);
    showPreview();composer();
    if (visible()) load('initial').then(connect).catch(()=>{status.textContent='Đang kết nối lại…';fallback();});
    return dispose;
}
document.querySelectorAll('[data-support-chat]').forEach(mountSupportChat);

