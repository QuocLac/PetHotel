import { mountSupportChat } from './support-chat.js';
const root = document.querySelector('[data-assistant-root]');
const form = root.querySelector('[data-assistant-form]');
const input = form.querySelector('textarea');
const submit = form.querySelector('button[type=submit]');
const thread = root.querySelector('[data-assistant-thread]');
const exchange = root.querySelector('[data-assistant-exchange]');
const initialGreeting = exchange.firstElementChild.cloneNode(true);
const prompts = root.querySelector('[data-assistant-prompts]');
const actions = new Map([
    ['/Contact', 'Liên hệ MyPet'], ['/About', 'Xem dịch vụ MyPet'], ['/Policies', 'Xem chính sách'],
    ['/Stay/Search', 'Tìm phòng cho bé'], ['/Pricing', 'Xem bảng giá'], ['/Grooming', 'Xem dịch vụ Spa'],
    ['/Customer/Grooming/New', 'Đặt lịch Spa'], ['/Customer/Bookings', 'Xem kỳ lưu trú'],
    ['/Customer/Grooming', 'Xem lịch Spa'], ['/Account/Login', 'Mở trang đăng nhập'],
    ['/Account/Register', 'Đăng ký MyPet'], ['/Account/ForgotPassword', 'Đặt lại mật khẩu'],
    ['/Customer/Pets/New', 'Thêm hồ sơ của bé']
]);
const next = ['Bước tiếp theo', 'Tôi cần làm gì tiếp theo?'];
const deposit = ['Tiền cọc', 'Khi nào tôi cần đặt cọc?'];
const spaPrice = ['Giá Spa', 'Spa có dịch vụ nào và giá bao nhiêu?'];
const spaPay = ['Khi nào trả tiền?', 'Khi nào thanh toán Spa?'];
const pet = ['Thêm hồ sơ bé', 'Thêm hồ sơ của bé thế nào?'];
const hints = {
    general: [['Chọn dịch vụ', 'Mây tư vấn giúp mình chọn dịch vụ cho bé nhé'],
        ['Chuẩn bị cho bé', 'Gửi bé lần đầu mình cần mang theo gì?'], ['Tạo tài khoản', 'Tạo tài khoản MyPet thế nào?']],
    'stay-search': [['Cách tính tiền phòng', 'MyPet tính giá lưu trú theo giờ thế nào?'], ['Giá phòng', 'Phòng lưu trú có giá bao nhiêu?']],
    'stay-pets': [next, pet],
    'stay-quote': [next, deposit],
    'stay-pending': [next, deposit],
    'stay-details': [next, ['Cách thanh toán', 'Tôi thanh toán ở đâu?']],
    spa: [spaPrice, ['Đặt lịch Spa', 'Đặt lịch Spa thế nào?']],
    'spa-booking': [next, spaPrice],
    'spa-quote': [next, spaPay],
    'spa-details': [next, spaPay],
    payment: [['Cách thanh toán', 'Tôi thanh toán bằng cách nào?'], ['Chờ xác nhận', 'Giao dịch đang chờ xác nhận thì làm gì?']],
    'payment-pending': [next],
    'payment-confirmed': [next],
    'payment-retry': [next],
    account: [['Đăng nhập Google', 'Đăng nhập với Google thế nào?'], ['Quên mật khẩu', 'Tôi quên mật khẩu thì làm gì?']],
    'pet-profile': [next, pet]
};
const fragment = document.location?.hash;
const selectedPayment = fragment?.startsWith('#payment-')
    ? document.getElementById(fragment.slice(1))?.querySelector('[data-assistant-step]')
    : null;
let context = selectedPayment?.dataset.assistantStep ?? root.dataset.assistantContext;
let conversation;
const recentTurns = [];
const handoffTokens = [];
let inFlight = false;
const ai = root.querySelector('[data-assistant-ai]');
const agent = root.querySelector('[data-assistant-service]');
const agentContent = root.querySelector('[data-agent-content]');
const agentBack = root.querySelector('[data-agent-back]');
const agentHistory = root.querySelector('[data-agent-history]');
const agentEndpoint = '/Customer/Support/Handoff';
const isCustomer = agent.dataset.customer === 'true';
let openDock = () => {};
let agentActive = false, agentGeneration = 0, disposeChat, pendingHandoff;
const aiPhoto = form.querySelector('[data-assistant-photo]');
const aiAttach = form.querySelector('[data-assistant-attach]');
const aiPreview = form.querySelector('[data-assistant-preview]');
let selectedAiPhoto = null, aiPhotoUrl = null;
const activeTicketKey = 'mypet-live-chat-ticket';
function rememberConversation(id) {
    try { if (id) sessionStorage.setItem(activeTicketKey,id); else sessionStorage.removeItem(activeTicketKey); } catch {}
}
function rememberedConversation() {
    try { return sessionStorage.getItem(activeTicketKey); } catch { return null; }
}
const categoryLabels = { GENERAL:'Hỗ trợ chung', PAYMENT:'Thanh toán', PET_HEALTH:'Sức khỏe thú cưng', COMPLAINT:'Phản ánh dịch vụ', BOOKING:'Đặt dịch vụ', SPECIAL_CARE:'Chăm sóc riêng', ACCOUNT:'Tài khoản' };
const validTicket = id => typeof id === 'string' && /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(id);

function element(tag, text, className) {
    const node = document.createElement(tag);
    if (text != null) node.textContent = text;
    if (className) node.className = className;
    return node;
}
function link(text, href, className = 'mp-agent-secondary') {
    const node = element('a', text, className); node.href = href; return node;
}
function button(text, handler, className = 'mp-agent-secondary') {
    const node = element('button', text, className); node.type = 'button'; node.addEventListener('click', handler); return node;
}
function saveHandoff(id) {
    if (!isCustomer || !validTicket(id) || !pendingHandoff?.tokens.length) return;
    try {
        const key = 'mypet-assistant-handoff:' + id.toLowerCase();
        const prior = JSON.parse(sessionStorage.getItem(key) || '[]');
        const tokens = [...new Set([...(Array.isArray(prior) ? prior : []), ...pendingHandoff.tokens])].filter(t => typeof t === 'string').slice(-3);
        sessionStorage.setItem(key, JSON.stringify(tokens));
    } catch {}
}
function agentVisibility() {
    agentContent.querySelector('[data-support-chat]')?.dispatchEvent(new Event('mypet:chat-visibility'));
}
function switchToAgent() {
    agentActive = true; ai.hidden = true; agent.hidden = false; agentHistory.hidden = !isCustomer;
    agentBack.disabled = false;
    const title = root.querySelector('#mypet-assistant-title'); if (title) title.textContent = 'Mây · MyPet';
    const subtitle = root.querySelector('.mp-assistant-masthead p'); if (subtitle) subtitle.textContent = 'Kết nối chăm sóc khách hàng';
    syncComposer();
}
function showAi() {
    ++agentGeneration; agentActive = false; pendingHandoff = null; rememberConversation(null); agent.hidden = true; ai.hidden = false;
    disposeChat?.(); disposeChat = null; agentContent.replaceChildren();
    exchange.replaceChildren(initialGreeting.cloneNode(true));recentTurns.length=0;handoffTokens.length=0;conversation=null;
    prompts.hidden=false;clearAiPhoto();
    const title = root.querySelector('#mypet-assistant-title'); if (title) title.textContent = 'Mây';
    const subtitle = root.querySelector('.mp-assistant-masthead p'); if (subtitle) subtitle.textContent = 'Trợ lý AI của MyPet';
    syncComposer(); input.focus({preventScroll:true});
}
agentBack.addEventListener('click', showAi);
function agentStatus(text, retry) {
    const status = element('div', null, 'mp-agent-status');
    status.append(element('p', text));
    if (retry) status.append(button('Thử lại', retry));
    status.append(link('Mở trang liên hệ', '/Contact'));
    agentContent.replaceChildren(status);
}
async function agentResponse(url, options) {
    const response = await fetch(url, { credentials:'same-origin', cache:'no-store', ...options });
    if (response.redirected || response.status === 401 || response.status === 403) throw new Error('auth');
    return response;
}
function showGuest() {
    const card = element('div', null, 'mp-agent-intro');
    card.append(element('h3','Kết nối với nhân viên MyPet'), element('p','Đăng nhập để trò chuyện riêng và theo dõi phản hồi. Nếu chưa có tài khoản, bạn vẫn có thể gửi lời nhắn qua trang liên hệ.'));
    card.append(link('Đăng nhập để trò chuyện','/Account/Login?returnUrl=%2FCustomer%2FSupport','mp-agent-primary'),link('Gửi lời nhắn không cần tài khoản','/Contact#message-title'));
    agentContent.replaceChildren(card);
}
function showAuthRequired() {
    const card = element('div', null, 'mp-agent-intro');
    card.append(element('h3','Phiên đăng nhập cần được xác thực lại'),element('p','Hãy đăng nhập để tiếp tục hội thoại riêng.'),link('Đăng nhập','/Account/Login?returnUrl=%2FCustomer%2FSupport','mp-agent-primary'));
    agentContent.replaceChildren(card);
}
async function openConversation(id, transfer = null) {
    if (!validTicket(id)) return;
    const generation = ++agentGeneration;
    disposeChat?.(); disposeChat = null; agentBack.disabled = false;
    agentStatus('Đang mở hội thoại…');
    try {
        const response = await agentResponse(agentEndpoint + '/' + id, {headers:{Accept:'text/html'}});
        if (generation !== agentGeneration || !agentActive) return;
        if (response.status === 404) { rememberConversation(null); return openOptions(); }
        if (!response.ok) throw Error('connection');
        const html = await response.text();
        if (generation !== agentGeneration || !agentActive) return;
        // Same-origin Razor partial; never insert model-generated HTML or customer text.
        const documentFragment = new DOMParser().parseFromString(html,'text/html');
        const chat = documentFragment.querySelector('[data-support-chat]');
        if (!chat || chat.dataset.ticket.toLowerCase() !== id.toLowerCase() || chat.dataset.role !== 'CUSTOMER') throw Error('connection');
        const imported = document.importNode(chat,true);
        const scroll = imported.querySelector('[data-chat-scroll]');
        if (transfer?.transcript && scroll) {
            const previous = transfer.transcript.cloneNode(true);
            previous.removeAttribute('data-assistant-exchange');
            previous.removeAttribute('role');
            previous.removeAttribute('aria-live');
            previous.removeAttribute('aria-relevant');
            previous.querySelectorAll('button, a, [data-live-confirm]').forEach(node=>node.remove());
            scroll.prepend(previous);
            const marker = element('p','Đã gửi yêu cầu hỗ trợ · Bạn có thể tiếp tục nhắn tin','mp-live-divider');
            previous.after(marker);
        }
        agentContent.replaceChildren(imported);
        saveHandoff(id); pendingHandoff = null;
        rememberConversation(id);
        disposeChat = mountSupportChat(imported, { initialPhoto: transfer?.photo, localFirst: transfer?.localFirst });
        imported.addEventListener('mypet:chat-state', event => {
            const subtitle = root.querySelector('.mp-assistant-masthead p');
            if (subtitle) subtitle.textContent = event.detail.label;
            if (['RESOLVED','CLOSED','REVOKED'].includes(event.detail.status)) rememberConversation(null);
        });
        imported.querySelector('textarea')?.focus({preventScroll:true});
    } catch (error) {
        if(generation!==agentGeneration || !agentActive)return;
        if(error.message==='auth')showAuthRequired();
        else agentStatus('Chưa mở được hội thoại. Yêu cầu và tin nhắn đã lưu vẫn được giữ.',()=>openConversation(id, transfer));
    }
}
function renderOptions(data) {
    const wrapper=element('div',null,'mp-agent-options');
    wrapper.append(element('h3','Hội thoại hỗ trợ'));
    const tickets=Array.isArray(data.tickets)?data.tickets.filter(t=>validTicket(t.id)).slice(0,5):[];
    if(!tickets.length)wrapper.append(element('p','Bạn chưa có hội thoại đang mở.'));
    for(const ticket of tickets){
        const row=button('',()=>openConversation(ticket.id),'mp-agent-ticket');
        row.append(element('strong',String(ticket.topic||ticket.code||'Hỗ trợ MyPet')),
            element('small',(ticket.status==='IN_PROGRESS'?'Đang được hỗ trợ':'Chờ tiếp nhận')+(ticket.unreadMessages>0?' · '+ticket.unreadMessages+' tin chưa đọc':'')));
        wrapper.append(row);
    }
    wrapper.append(link('Xem toàn bộ lịch sử','/Customer/Support'),button('Bắt đầu trò chuyện mới',()=>{showAi();beginHandoff();},'mp-agent-primary'));
    agentContent.replaceChildren(wrapper);
}
async function openOptions() {
    switchToAgent();const generation=++agentGeneration;disposeChat?.();disposeChat=null;
    if(!isCustomer){showGuest();return;}
    agentStatus('Đang tải hội thoại…');
    try {
        const response=await agentResponse(agentEndpoint,{headers:{Accept:'application/json'}});
        if(!response.ok)throw Error('connection');
        const data=await response.json();
        if(generation===agentGeneration&&agentActive)renderOptions(data);
    }catch(e){if(generation!==agentGeneration||!agentActive)return;if(e.message==='auth')showAuthRequired();else agentStatus('Chưa tải được lịch sử hỗ trợ.',openOptions);}
}
function beginHandoff(question = '', category = 'GENERAL', priority = 'NORMAL', tokens = [], target = null, photo = null) {
    if(agentActive || pendingHandoff?.busy) return;
    if(pendingHandoff?.card?.isConnected) { pendingHandoff.card.scrollIntoView({block:'nearest'}); return; }
    const bubble=target || message('may');
    if(!target)bubble.append(paragraph('Mây sẽ giúp bạn kết nối với nhân viên MyPet.'));
    if(!isCustomer) {
        const guest=element('div',null,'mp-live-confirm');
        guest.append(paragraph('Đăng nhập để trò chuyện riêng với nhân viên.'),link('Đăng nhập','/Account/Login?returnUrl=%2FContact','mp-assistant-escalate'),link('Gửi yêu cầu liên hệ','/Contact#message-title'));
        bubble.append(guest);scrollToLatest();return;
    }
    const body=question.trim() || 'Tôi cần nhân viên MyPet hỗ trợ.';
    const card=element('div',null,'mp-live-confirm');card.dataset.liveConfirm='';
    const state={question:body,category,priority,tokens:[...tokens],card,busy:false,intent:null,photo};
    pendingHandoff=state;
    card.append(element('strong',categoryLabels[category]||categoryLabels.GENERAL),
        paragraph('Nhân viên sẽ tiếp nhận ngay trong cuộc trò chuyện này. Bạn có thể gửi thêm tin nhắn và ảnh trong lúc chờ.'));
    if(priority==='URGENT')card.append(element('p','Nếu bé đang nguy hiểm, hãy liên hệ trực tiếp cơ sở thú y hoặc nhân viên đang chăm sóc. Đừng chờ chat.','mp-agent-urgent'));
    const notice=element('p','Khi kết nối, MyPet sẽ sử dụng tài khoản và tin nhắn này để xử lý yêu cầu.','mp-live-notice');
    if(photo)card.append(paragraph('Ảnh chưa được gửi. Sau khi kết nối, bạn có thể gửi ảnh cho nhân viên từ ô soạn tin. Mây chưa phân tích ảnh.'));
    card.append(notice);
    const policy=link('Cách MyPet sử dụng thông tin','/Policies','mp-live-policy');card.append(policy);
    const status=element('p',null,'mp-agent-error');status.setAttribute('role','alert');status.hidden=true;
    async function prepare() {
        const response=await agentResponse(agentEndpoint+'/Live',{headers:{Accept:'application/json'}});
        if(!response.ok)throw Error('Chưa thể kết nối lúc này. Vui lòng thử lại.');
        const data=await response.json();
        if(typeof data.intent!=='string'||typeof data.purposeUrl!=='string'||!data.purposeUrl.startsWith('/Policies/'))throw Error('Chưa thể tải chính sách hỗ trợ.');
        state.intent=data.intent;policy.href=data.purposeUrl;
        notice.textContent='Xác nhận kết nối đồng nghĩa bạn đồng ý sử dụng tài khoản và tin nhắn này theo chính sách hỗ trợ.';
    }
    const confirm=button('Kết nối nhân viên',async()=>{
        if(state.busy||agentActive||pendingHandoff!==state)return;
        state.busy=true;confirm.disabled=true;cancel.disabled=true;status.hidden=true;syncComposer();
        try {
            if(!state.intent) {
                await prepare();
                confirm.textContent='Kết nối nhân viên';
                status.textContent='Chính sách đã được tải. Hãy xác nhận kết nối.';status.hidden=false;
                return;
            }
            const body=new URLSearchParams({Intent:state.intent,TopicSummary:state.question,PurposeAcknowledged:'true',
                __RequestVerificationToken:form.querySelector('input[name=__RequestVerificationToken]').value});
            const response=await agentResponse(agentEndpoint+'/Live',{method:'POST',body,headers:{Accept:'application/json'}});
            const result=await response.json().catch(()=>({}));
            if(!response.ok||!validTicket(result.id)) {
                if(response.status===409&&!result.commitUnknown){state.intent=null;confirm.textContent='Tải lại thông tin hỗ trợ';}
                throw Error(result.message||'Chưa xác nhận được yêu cầu. Hãy thử lại cùng nội dung.');
            }
            const transcript=exchange.cloneNode(true);
            card.remove();
            rememberConversation(result.id);
            switchToAgent();
            await openConversation(result.id,{transcript,photo:state.photo,localFirst:question.trim()?state.question:null});
        }catch(error){
            status.textContent=error.message==='auth'?'Phiên đăng nhập đã hết hạn. Hãy đăng nhập lại.':error.message||'Kết nối gián đoạn. Hãy thử lại.';
            status.hidden=false;
        }finally{state.busy=false;confirm.disabled=false;cancel.disabled=false;syncComposer();}
    },'mp-assistant-escalate');
    const cancel=button('Tiếp tục với Mây',()=>{
        if(state.busy)return;card.remove();if(pendingHandoff===state)pendingHandoff=null;
        if(state.photo)chooseAiPhoto(state.photo);
        syncComposer();
    },'mp-live-cancel');
    card.append(confirm,cancel,status);bubble.append(card);syncComposer();scrollToLatest();
    confirm.disabled=true;
    prepare().catch(error=>{
        if(pendingHandoff!==state)return;
        status.textContent=error.message==='auth'?'Phiên đăng nhập đã hết hạn. Hãy đăng nhập lại.':error.message;
        status.hidden=false;confirm.textContent='Tải lại thông tin hỗ trợ';
    }).finally(()=>{if(pendingHandoff===state&&!state.busy)confirm.disabled=false;});
}
root.querySelector('[data-assistant-handoff]')?.addEventListener('click', event => { event.preventDefault();beginHandoff(); });
document.addEventListener('click', event => {
    if (!(event.target instanceof Element) || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    const trigger = event.target.closest('[data-open-support]');
    if (!trigger) return;
    event.preventDefault();
    if(pendingHandoff?.busy)return;
    openDock();
    const ticket = trigger.dataset.supportTicket;
    if (isCustomer && validTicket(ticket)) { pendingHandoff = null; switchToAgent(); openConversation(ticket); }
    else if (!agentActive) beginHandoff();
});


function showHints() {
    prompts.replaceChildren(...(hints[context] ?? hints.general).map(([label, question]) => {
        const prompt = document.createElement('button');
        prompt.type = 'button';
        prompt.textContent = label;
        prompt.addEventListener('click', () => {
            if (inFlight) return;
            input.value = question;
            syncComposer();
            form.requestSubmit();
        });
        return prompt;
    }));
}

function followStep(event) {
    if (!(event.target instanceof Element) || root.contains(event.target)) return;
    const step = event.target.closest('[data-assistant-step]')?.dataset.assistantStep ?? root.dataset.assistantContext;
    if (step === context || !Object.hasOwn(hints, step)) return;
    context = step;
    showHints();
}
document.addEventListener('focusin', followStep);
document.addEventListener('pointerdown', followStep);
showHints();

const launcher = root.querySelector('[data-assistant-launcher]');
const panel = root.querySelector('[data-assistant-popover]');
if (panel) {
    const close = panel.querySelector('[data-assistant-close]');
    const nativeLayer = typeof panel.showPopover === 'function';
    root.querySelector('[data-assistant-link]').hidden = true;
    launcher.hidden = false;
    panel.hidden = !nativeLayer;

    function setOpen(open) {
        if (nativeLayer) {
            if (open) panel.showPopover();
            else panel.hidePopover();
        } else {
            panel.hidden = !open;
            panel.classList.toggle('mp-assistant-popover-open', open);
        }
        launcher.setAttribute('aria-expanded', String(open));
        (open ? close : launcher).focus({ preventScroll: true });
        // Reopening this dock retains its current mode; new pages never auto-select an old ticket.
        agentVisibility();
    }

    const isOpen = () => launcher.getAttribute('aria-expanded') === 'true';
    openDock = () => { if (!isOpen()) setOpen(true); };
    launcher.addEventListener('click', () => {
        const opening=!isOpen();setOpen(opening);
        const saved=rememberedConversation();
        if(opening&&isCustomer&&!agentActive&&!pendingHandoff&&validTicket(saved)){
            switchToAgent();openConversation(saved);
        }
    });
    close.addEventListener('click', () => setOpen(false));
    document.addEventListener('keydown', event => {
        if (event.key !== 'Escape' || event.defaultPrevented || !isOpen()) return;
        event.preventDefault();
        event.stopPropagation();
        setOpen(false);
    });
}

function syncComposer() {
    submit.disabled = agentActive || inFlight || !!pendingHandoff?.busy || (!input.value.trim()&&!selectedAiPhoto);
    if(aiAttach)aiAttach.disabled=agentActive||inFlight||!!pendingHandoff?.busy;
    const shortcut=root.querySelector('.mp-assistant-handoff');
    if(shortcut)shortcut.hidden=!!pendingHandoff?.card?.isConnected;
}
function clearAiPhoto() {
    selectedAiPhoto=null;if(aiPhotoUrl)URL.revokeObjectURL(aiPhotoUrl);aiPhotoUrl=null;
    if(aiPreview){aiPreview.replaceChildren();aiPreview.hidden=true;}syncComposer();
}
function chooseAiPhoto(file) {
    if(!aiPhoto||!file||agentActive||inFlight||pendingHandoff?.busy)return;
    if(!['image/jpeg','image/png','image/webp'].includes(file.type)||file.size<=0||file.size>2097152){
        message('may').append(paragraph('Chọn một ảnh JPG, PNG hoặc WebP tối đa 2 MB.'));scrollToLatest();return;
    }
    clearAiPhoto();selectedAiPhoto=file;aiPhotoUrl=URL.createObjectURL(file);
    const image=element('img');image.src=aiPhotoUrl;image.alt='Ảnh đang chờ gửi cho nhân viên';
    const caption=element('span',file.name||'Ảnh đính kèm','sp-chat-file-name');
    const remove=button('×',clearAiPhoto,'sp-chat-clear');remove.setAttribute('aria-label','Bỏ ảnh');
    aiPreview.append(image,caption,remove);aiPreview.hidden=false;syncComposer();input.focus();
}
aiAttach?.addEventListener('click',()=>aiPhoto?.click());
aiPhoto?.addEventListener('change',()=>{chooseAiPhoto(aiPhoto.files[0]);aiPhoto.value='';});
input.addEventListener('paste',event=>{
    if(!aiPhoto)return;
    const images=Array.from(event.clipboardData?.items??[]).filter(item=>item.kind==='file'&&item.type.startsWith('image/'));
    if(!images.length)return;event.preventDefault();
    if(images.length===1)chooseAiPhoto(images[0].getAsFile());
    else {message('may').append(paragraph('Mỗi tin nhắn hỗ trợ một ảnh.'));scrollToLatest();}
});
ai.addEventListener('dragover',event=>{if(aiPhoto&&Array.from(event.dataTransfer?.types??[]).includes('Files'))event.preventDefault();});
ai.addEventListener('drop',event=>{
    if(!aiPhoto||!Array.from(event.dataTransfer?.types??[]).includes('Files'))return;
    event.preventDefault();const files=Array.from(event.dataTransfer.files);
    if(files.length===1)chooseAiPhoto(files[0]);
    else {message('may').append(paragraph('Mỗi tin nhắn hỗ trợ một ảnh.'));scrollToLatest();}
});

function message(author) {
    const item = document.createElement('li');
    item.classList.add('mp-assistant-message', `mp-assistant-message--${author}`);
    const name = document.createElement('span');
    name.className = 'visually-hidden';
    name.textContent = author === 'may' ? 'Mây' : 'Bạn';
    item.append(name);
    if (author === 'may') {
        const avatar = document.createElement('img');
        avatar.className = 'mp-assistant-message-avatar';
        avatar.src = '/images/mypet/may-mascot.svg';
        avatar.alt = '';
        avatar.width = 28;
        avatar.height = 30;
        item.append(avatar);
    }
    const bubble = document.createElement('div');
    bubble.className = 'mp-assistant-bubble';
    item.append(bubble);
    exchange.append(item);
    if (exchange.children.length > 33) exchange.firstElementChild.remove();
    return bubble;
}

function paragraph(value) {
    const text = document.createElement('p');
    text.textContent = value;
    return text;
}

function scrollToLatest() {
    thread.scrollTop = thread.scrollHeight;
}

function renderReply(bubble, answers) {
    bubble.replaceChildren();
    const links = new Set();
    for (const answer of answers) {
        if (typeof answer?.text !== 'string' || !answer.text.trim()) continue;
        bubble.append(paragraph(answer.text));
        if (actions.has(answer.link)) links.add(answer.link);
    }
    if (!bubble.hasChildNodes()) {
        bubble.append(paragraph('Mây chưa tìm được câu trả lời. Bạn thử nói rõ hơn điều mình cần hỏi nhé.'));
        return;
    }
    if (links.size) {
        const linksRow = document.createElement('div');
        linksRow.className = 'mp-assistant-actions';
        for (const href of links) {
            const link = document.createElement('a');
            link.href = href;
            link.textContent = actions.get(href);
            linksRow.append(link);
        }
        bubble.append(linksRow);
    }
}

async function send(request, bubble) {
    if (inFlight) return;
    inFlight = true;
    syncComposer();
    const typing = document.createElement('span');
    typing.className = 'visually-hidden';
    typing.textContent = 'Mây đang trả lời';
    const dots = document.createElement('span');
    dots.className = 'mp-assistant-typing';
    dots.setAttribute('aria-hidden', 'true');
    dots.append(document.createElement('i'), document.createElement('i'), document.createElement('i'));
    bubble.replaceChildren(typing, dots);
    scrollToLatest();

    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(), 18000);
    try {
        const body = new URLSearchParams(new FormData(form));
        body.set('question', request.question);
        body.set('context', request.context);
        if (request.conversation) body.set('conversation', request.conversation);
        if (request.history.length) body.set('history', JSON.stringify(request.history));
        const result = await fetch(form.action, { method: 'POST', body, signal: controller.signal });
        if (!result.ok) {
            const error = result.status === 429 ? 'Bạn nhắn hơi nhanh. Chờ một chút rồi gửi lại nhé.' : 'Mây chưa gửi được câu trả lời.';
            throw new Error(error);
        }
        const answers = await result.json();
        if (!Array.isArray(answers)) throw new TypeError('Expected a list of answers');
        const handoff = result.headers.get('X-MyPet-Assistant-Handoff');
        if (handoff) { handoffTokens.push(handoff); if (handoffTokens.length > 3) handoffTokens.shift(); }
        const service = result.headers.get('X-MyPet-Chat-Service');
        if (['spa', 'stay', 'account', 'pet'].includes(service)) conversation = service;
        const escalation = result.headers.get('X-MyPet-Human-Support') === '1';
        renderReply(bubble, escalation && isCustomer ? answers.map(answer=>({...answer,link:''})) : answers);
        const answer = answers.map(item => typeof item?.text === 'string' ? item.text : '').filter(Boolean).join('\n');
        if (answer) {
            recentTurns.push({ question: request.question, answer: answer.slice(0, 500) });
            if (recentTurns.length > 3) recentTurns.shift();
        }
        if (escalation && !agentActive) {
            const category = result.headers.get('X-MyPet-Support-Category') || 'GENERAL';
            const priority = result.headers.get('X-MyPet-Support-Priority') || 'NORMAL';
            const tokens = handoff ? [handoff] : [];
            beginHandoff(request.question,category,priority,tokens,bubble);
        }
    } catch (error) {
        const retry = document.createElement('button');
        retry.className = 'mp-assistant-retry';
        retry.type = 'button';
        retry.textContent = 'Gửi lại';
        retry.addEventListener('click', () => send(request, bubble));
        const text = error.message === 'Bạn nhắn hơi nhanh. Chờ một chút rồi gửi lại nhé.'
            ? error.message : 'Mây chưa gửi được câu trả lời. Bạn có thể gửi lại tin nhắn này.';
        bubble.replaceChildren(paragraph(text), retry);
    } finally {
        clearTimeout(timeout);
        inFlight = false;
        syncComposer();
        if (bubble.parentElement === exchange.lastElementChild) scrollToLatest();
    }
}

input.addEventListener('input', syncComposer);
input.addEventListener('keydown', event => {
    if (event.key !== 'Enter' || event.shiftKey || event.isComposing || event.keyCode === 229) return;
    event.preventDefault();
    if (!submit.disabled) form.requestSubmit();
});

form.addEventListener('submit', event => {
    event.preventDefault();
    const question = input.value.trim();
    if ((!question&&!selectedAiPhoto) || inFlight || agentActive || pendingHandoff?.busy) return;
    if(pendingHandoff?.card?.isConnected){pendingHandoff.card.remove();pendingHandoff=null;}
    if(selectedAiPhoto){
        const photo=selectedAiPhoto;
        message('you').append(paragraph(question||'Tôi cần nhân viên hỗ trợ về ảnh đính kèm.'));
        input.value='';clearAiPhoto();
        beginHandoff(question||'Tôi cần nhân viên hỗ trợ về ảnh đính kèm.','GENERAL','NORMAL',[],null,photo);
        return;
    }
    const request = { question, context, conversation, history: [...recentTurns] };
    message('you').append(paragraph(question));
    prompts.hidden = true;
    input.value = '';
    send(request, message('may'));
});

form.hidden = false;
prompts.hidden = false;
syncComposer();
