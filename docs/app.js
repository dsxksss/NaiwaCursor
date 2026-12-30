(() => {
  "use strict";
  const $ = s => document.querySelector(s);
  const arena = $('#arena'), paper = $('canvas'), ctx = paper.getContext('2d');
  const sample = $('#sample'), bubble = $('#prompt'), anim = window.NaiwaMotion;
  const buttons = Array.from(document.querySelectorAll('[data-motion]'));
  const scratch = document.createElement('canvas'), brush = scratch.getContext('2d');
  scratch.width = scratch.height = 384;
  const quiet = matchMedia('(prefers-reduced-motion:reduce)').matches;
  let x = .5, y = .474, pointer = null, tint = '#1b1b1b', pressing = false;
  let time = performance.now(), started = time, lastMove = time, stepTime = 0;
  let pose = quiet ? 'idle' : 'wave', forced = !quiet, left = false, selecting = false;
  let visible = true, burst = null, width = 0, height = 0, scale = 1, zoom = .96;
  const clamp = (x,a,b) => Math.min(b, Math.max(a,x));
  function resize() {
    width = arena.clientWidth; height = arena.clientHeight;
    scale = Math.min(devicePixelRatio || 1,2);
    paper.width = width*scale; paper.height = height*scale;
    ctx.setTransform(scale,0,0,scale,0,0);
  }
  new ResizeObserver(resize).observe(arena);
  function play(action, lock = false) {
    if (action === pose && !lock) return;
    started = performance.now(); lastMove = started; pose = action; forced = lock;
    buttons.forEach(b => b.setAttribute('aria-pressed', b.dataset.motion === action));
    anim.ready(action).catch(() => { bubble.textContent = '动画加载失败，请刷新'; bubble.style.opacity=1; });
  }
  function aim(e) {
    if(e.target === sample || selecting) {pointer = null;return;}
    const b = arena.getBoundingClientRect();
    pointer = {x:(e.clientX-b.left)/width, y:(e.clientY-b.top)/height};
    lastMove = performance.now();
    if(forced && pose !== 'roll') forced = false;
    bubble.style.opacity = 0;
  }
  arena.onpointermove = aim;
  arena.onpointerdown = e => {
    if(e.target === sample) return;
    pressing = true; arena.setPointerCapture(e.pointerId); aim(e);
    if(pointer) burst = {...pointer, at: performance.now()};
  };
  arena.onpointerup = e => { pressing = false; if(e.pointerType !== 'mouse') pointer = null; };
  arena.onpointercancel = () => { pressing = false;pointer = null; };
  arena.onpointerleave = () => { if(!pressing) pointer = null; };
  arena.onwheel = () => { if(!selecting && pose !== 'roll') play('roll',true); };
  document.addEventListener('selectionchange',() => {
    const s = getSelection();
    selecting = !s.isCollapsed && (sample.contains(s.anchorNode)||sample.contains(s.focusNode));
    if(selecting) { pointer = null; pressing = false; bubble.style.opacity = 0; play('sad',true); }
  });
  buttons.forEach(b => b.onclick = () => {
    if(selecting) getSelection().removeAllRanges();
    selecting = false; pressing = false; pointer = null; bubble.style.opacity = 0;
    play(b.dataset.motion,true);
  });
  const colors = [...document.querySelectorAll('.swatches button')];
  colors.forEach(b => b.onclick = () => {
    colors.forEach(v => v.setAttribute('aria-pressed', v===b));
    tint = b.style.getPropertyValue('--t');
    burst = {x:.78, y:.49, at:performance.now()}; bubble.style.opacity = 0;
  });
  function drawPointer(px,py) {
    ctx.save();ctx.translate(px,py);ctx.scale(width<400?.77:1,width<400?.77:1);
    ctx.lineJoin='round';ctx.lineWidth=4;ctx.strokeStyle='white';ctx.fillStyle=tint;
    ctx.beginPath();ctx.moveTo(0,0);ctx.lineTo(8,31);ctx.lineTo(14,22);
    ctx.lineTo(23,32);ctx.lineTo(29,26);ctx.lineTo(19,17);ctx.lineTo(30,13);
    ctx.closePath();ctx.stroke();ctx.fill();ctx.restore();
  }
  function frame(now) {
    if(!visible) return;
    const dt = clamp((now-time)/1000,0,.05);time = now;
    const since = (now-started)/1000;
    if(forced && since >= anim.duration[pose] && !selecting) play('idle');
    zoom += ((pointer || selecting ? .59 : .96) - zoom) * (1 - Math.exp(-dt * 14));
    const size = height*zoom;
    const tx = selecting ? .25 : pointer ? clamp(pointer.x,.16,.84) : .50;
    const ty = selecting ? .28 : pointer ? clamp(pointer.y,.24,.67) : .474;
    const dx = (tx-x)*width, dy = (ty-y)*height, distance = Math.hypot(dx,dy);
    const stop = pointer ? size*.29 : .65;
    const amount = Math.min(Math.max(0,distance-stop)*(1-Math.exp(-dt*9)),width*dt*1.45);
    if(amount > 0 && width && height){
      x += amount*dx/distance/width; y += amount*dy/distance/height;
      if(Math.abs(dx) > 4) left = dx<0;
      stepTime += amount/Math.max(1,size*.59);
    }
    if(!forced && !selecting) {
      if(pressing) play('drag');
      else if(pointer && distance>stop+4) play(distance>stop+width*.13?'run':'walk');
      else if(pose!=='idle') play('idle');
      else if(!quiet && now-lastMove>3500) play(Math.random()<.35?'sad':'laugh',true);
    }
    const t = pose==='run' || pose==='walk' ? stepTime : quiet && pose==='idle' ? 0 : (now-started)/1000;
    brush.clearRect(0,0,384,384);
    if(anim.draw(brush,pose,t,192,192,384, left && ['walk','run','drag','roll'].includes(pose))){
      ctx.clearRect(0,0,width,height);
      ctx.drawImage(scratch,x*width-size/2,y*height-size/2,size,size);
      if(burst){
        const u = clamp((now-burst.at)/420,0,1);
        ctx.save();ctx.translate(burst.x*width, burst.y*height);
        ctx.strokeStyle = tint;ctx.lineWidth = 4;ctx.lineCap = 'round'; ctx.globalAlpha = 1-u;
        for(let k=0;k<10;k++) {
          ctx.rotate(Math.PI/5);ctx.beginPath();ctx.moveTo(13+u*23,0);ctx.lineTo(24+u*20,0);ctx.stroke();
        }
        ctx.restore();if(u>=1) burst=null;
      }
      if(pointer) drawPointer(pointer.x*width,pointer.y*height);
      else if(!selecting) drawPointer(width*.78,height*.49);
    }
    requestAnimationFrame(frame);
  }
  new IntersectionObserver(([e])=>{
    if(!visible && e.isIntersecting) requestAnimationFrame(frame);
    visible=e.isIntersecting;
  }).observe(arena);
  resize();requestAnimationFrame(frame);
  const menu = $('#menu'), short = $('#short');
  const chapters = [
    [0,'角色商店','点圆心的角色商店。当前只有奶蛙，点返回即可继续设置。'],
    [4.4,'大小','四档大小，最小 48 px，最大 128 px。'],
    [7.3,'速度','从悠闲的 0.7× 到冲刺的 1.8×，共五档。'],
    [9,'跟随','可选自然追赶或原站跟随，还能切换自绘指针与点击反馈。'],
    [13.8,'反馈颜色','开启点击反馈后，给扩散的短线挑个颜色。'],
    [17.1,'指针颜色','开启自绘指针后，在圆盘里滑动色盘。'],
    [20.9,'互动','单独开关滚轮打滚、晃动、窗口互动和菜单音效。'],
    [24.4,'开机自启','想让奶蛙登录时出现，可以在开机菜单里启用自启。'],
    [26.1,'委屈','点表演里的委屈，在圆心看它掉小珍珠。'],
    [29.9,'捧腹大笑','点捧腹大笑，表演时菜单会一直留在原处。']
  ];
  const stamp = t => '00:'+String(Math.floor(t)).padStart(2,'0');
  const rows = chapters.map(([at,name])=>{
    const b=document.createElement('button'); b.innerHTML='<small>'+stamp(at)+'</small>'+name;
    b.onclick=()=>{menu.currentTime=at;sync();menu.play().catch(()=>{});};
    $('.chapters').appendChild(b);return b;
  });
  function sync(){
    let j=0;while(j+1<chapters.length && menu.currentTime+.001>=chapters[j+1][0]) j++;
    rows.forEach((r,i)=>r.setAttribute('aria-pressed',i===j));
    $('#explain').textContent=chapters[j][2];$('#clock').textContent=stamp(menu.currentTime);
  }
  sync();menu.ontimeupdate=sync;menu.onseeked=sync;
  menu.onplay=()=>short.pause();short.onplay=()=>menu.pause();
  $('#watch').onclick=()=>{short.scrollIntoView({block:'center'});if(short.paused) short.play();else short.pause()};
  short.onplaying=()=>$('#watch').textContent='Ⅱ　暂停播放';
  short.onpause=()=>$('#watch').textContent='▶　播放介绍短片';
})();