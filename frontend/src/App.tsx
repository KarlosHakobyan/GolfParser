import { useEffect, useState } from "react";
import { Activity, ArrowDownToLine, Calculator, CircleHelp, FileSpreadsheet, Flag, Link2, Loader2, Plus, RefreshCw, Trophy, Upload, Users, Sun, Moon, LogOut, Trash2 } from "lucide-react";

const API = import.meta.env.VITE_API_BASE_URL || "http://localhost:5080/api";
type Tournament = { id:number; name:string; source:string; sourceUrl:string; status:string; isPlayoff:boolean; playerCount:number; createdAtUtc:string };
type Player = { id:number; name:string; countryCode?:string; position?:number; round1?:number; round2?:number; round3?:number; round4?:number; total?:number; toPar?:number; status:string };
type Calc = any;
type SportradarScheduleItem = { id:string; name:string; status:string; startDate?:string; endDate?:string; venue?:string; country?:string; tour:string; seasonYear:number };

export default function App() {
  const [tournaments,setTournaments] = useState<Tournament[]>([]);
  const [selected,setSelected] = useState<number|null>(null);
  const [detail,setDetail] = useState<any>(null);
  const [calc,setCalc] = useState<Calc|null>(null);
  const [url,setUrl] = useState("");
  const [name,setName] = useState("");
  const [srTour,setSrTour] = useState("pga");
  const [srYear,setSrYear] = useState("2026");
  const [srTournamentId,setSrTournamentId] = useState("");
  const [srSchedule,setSrSchedule] = useState<SportradarScheduleItem[]>([]);
  const [srScheduleLoaded,setSrScheduleLoaded] = useState(false);
  const [busy,setBusy] = useState(false);
  const [message,setMessage] = useState("");
  const [tab,setTab] = useState<"leaderboard"|"markets">("leaderboard");
  const [theme,setTheme] = useState<"dark"|"light">(() =>
    localStorage.getItem("golf-parser-theme") === "light" ? "light" : "dark"
  );
  const [authToken,setAuthToken] = useState<string|null>(() => localStorage.getItem("golf-parser-token"));
  const [authUser,setAuthUser] = useState<any>(() => {
    try { return JSON.parse(localStorage.getItem("golf-parser-user") || "null"); } catch { return null; }
  });

  function handleLogin(data:any) {
    localStorage.setItem("golf-parser-token", data.accessToken);
    localStorage.setItem("golf-parser-user", JSON.stringify(data.user));
    setAuthToken(data.accessToken);
    setAuthUser(data.user);
  }

  function logout() {
    localStorage.removeItem("golf-parser-token");
    localStorage.removeItem("golf-parser-user");
    setAuthToken(null);
    setAuthUser(null);
    setTournaments([]);
    setSelected(null);
    setDetail(null);
    setCalc(null);
  }

  async function apiFetch(input:RequestInfo|URL, init:RequestInit = {}) {
    const headers = new Headers(init.headers || {});
    const token = localStorage.getItem("golf-parser-token");
    if (token) headers.set("Authorization", `Bearer ${token}`);
    const response = await fetch(input, { ...init, headers });
    if (response.status === 401) logout();
    return response;
  }

  useEffect(() => {
    document.documentElement.dataset.theme = theme;
    localStorage.setItem("golf-parser-theme", theme);
  }, [theme]);

  async function load() {
    try { const r=await apiFetch(`${API}/tournaments`); if(!r.ok) throw new Error("API unavailable"); const data=await r.json(); setTournaments(data); }
    catch { setMessage("Backend is not connected. Start the ASP.NET API on http://localhost:5080."); }
  }
  async function openTournament(id:number) {
    setSelected(id); setCalc(null);
    const [d,c]=await Promise.all([apiFetch(`${API}/tournaments/${id}`),apiFetch(`${API}/tournaments/${id}/calculations`)]);
    if(d.ok) setDetail(await d.json()); if(c.ok) setCalc(await c.json());
  }
  useEffect(()=>{ if(authToken) load(); },[authToken]);
  if (!authToken) return <LoginScreen onLogin={handleLogin} theme={theme} />;
  async function importUrl(e:React.FormEvent) {
    e.preventDefault(); setBusy(true); setMessage("");
    try {
      const r=await apiFetch(`${API}/tournaments/import`,{method:"POST",headers:{"Content-Type":"application/json"},body:JSON.stringify({url,name:name||null})});
      const data=await r.json(); if(!r.ok) throw new Error(data.message||"Import failed");
      setMessage(data.message); setUrl(""); setName(""); await load(); await openTournament(data.tournamentId);
    } catch(err:any) { setMessage(err.message); } finally { setBusy(false); }
  }
  async function loadSportradarSchedule() {
    setBusy(true); setMessage(""); setSrScheduleLoaded(false); setSrSchedule([]);
    try {
      const r=await apiFetch(`${API}/tournaments/sportradar/schedule?tour=${encodeURIComponent(srTour)}&seasonYear=${encodeURIComponent(srYear)}`);
      const data=await r.json(); if(!r.ok) throw new Error(data.message||"Could not load Sportradar schedule");
      const items:SportradarScheduleItem[]=data.tournaments||[];
      setSrSchedule(items); setSrScheduleLoaded(true);
      if(items.length) {
        const preferred=items.find(x=>/hero world challenge/i.test(x.name)) || items.find(x=>/australian open/i.test(x.name)) || items[0];
        setSrTournamentId(preferred.id);
      } else {
        setSrTournamentId("");
        setMessage("Sportradar returned an empty schedule for this tour and season.");
      }
    } catch(err:any) { setMessage(err.message||"Schedule request failed"); }
    finally { setBusy(false); }
  }
  async function importSelectedSportradar() {
    if(!srTournamentId) { setMessage("Select a tournament from the schedule first."); return; }
    const item=srSchedule.find(x=>x.id===srTournamentId);
    setBusy(true); setMessage("");
    try {
      const r=await apiFetch(`${API}/tournaments/import-sportradar`,{method:"POST",headers:{"Content-Type":"application/json"},body:JSON.stringify({tour:srTour,seasonYear:Number(srYear),tournamentId:srTournamentId,name:item?.name||null,sourceUrl:"https://developer.sportradar.com/golf"})});
      const data=await r.json(); if(!r.ok) throw new Error(data.message||"Sportradar import failed");
      setMessage(data.message); await load(); await openTournament(data.tournamentId);
    } catch(err:any) { setMessage(err.message||"Sportradar import failed"); }
    finally { setBusy(false); }
  }
  async function importSportradar(e:React.FormEvent) {
    e.preventDefault(); setBusy(true); setMessage("");
    try {
      const r=await apiFetch(`${API}/tournaments/import-sportradar`,{method:"POST",headers:{"Content-Type":"application/json"},body:JSON.stringify({tour:srTour,seasonYear:Number(srYear),tournamentId:srTournamentId,sourceUrl:url||null,name:name||null})});
      const data=await r.json(); if(!r.ok) throw new Error(data.message||"Sportradar import failed");
      setMessage(data.message); await load(); await openTournament(data.tournamentId);
    } catch(err:any) { setMessage(err.message); } finally { setBusy(false); }
  }
  async function uploadCsv(file?:File) {
    if(!file||!selected) return;
    const fd=new FormData(); fd.append("file",file); setBusy(true);
    try { const r=await apiFetch(`${API}/tournaments/${selected}/players/import-csv`,{method:"POST",body:fd}); const d=await r.json(); if(!r.ok) throw new Error(d.message); setMessage(`Imported ${d.imported} players from CSV.`); await openTournament(selected); await load(); }
    catch(e:any){setMessage(e.message||"CSV import failed");} finally{setBusy(false);}
  }
  async function togglePlayoff(value:boolean) {
    if(!selected)return;
    await apiFetch(`${API}/tournaments/${selected}/playoff`,{method:"PATCH",headers:{"Content-Type":"application/json"},body:JSON.stringify({isPlayoff:value})});
    await openTournament(selected);
  }
  async function deleteTournament(e:React.MouseEvent,id:number,tournamentName:string) {
    e.stopPropagation();
    if(!window.confirm(`Remove "${tournamentName}" from your Library? This also deletes its imported player data.`)) return;
    try {
      const response=await apiFetch(`${API}/tournaments/${id}`,{method:"DELETE"});
      if(!response.ok) throw new Error("Could not delete this tournament.");
      if(selected===id){setSelected(null);setDetail(null);setCalc(null);}
      setMessage(`Removed ${tournamentName} from Library.`);
      await load();
    } catch(error:any) { setMessage(error.message||"Delete failed."); }
  }
  const players:Player[]=detail?.players||[];
  return <div className="shell">
    <aside className="sidebar">
      <div className="brand"><div className="brandIcon"><Flag size={21}/></div><div><b>Golf Parser</b><small>TOURNAMENT LAB</small></div></div>
      <div className="navLabel">WORKSPACE</div>
      <button className="nav active"><Activity size={17}/> Tournament analysis</button>
      <div className="navLabel">LIBRARY</div>
      <div className="tournamentList">{tournaments.map(t=><div key={t.id} className={`tournamentItem ${selected===t.id?"chosen":""}`}><button className={`tournamentLink ${selected===t.id?"chosen":""}`} onClick={()=>openTournament(t.id)} title={t.name}><Trophy size={15}/><span>{t.name}</span></button><button className="removeTournament" title={`Remove ${t.name}`} aria-label={`Remove ${t.name}`} onClick={e=>deleteTournament(e,t.id,t.name)}><Trash2 size={14}/></button></div>)}</div>
      <div className="sidebarBottom"><CircleHelp size={16}/> <span>Golf Parser MVP</span></div>
    </aside>
    <main className="main">
      <header className="topbar"><div><span className="crumb">Workspace</span><span className="slash">/</span><b>Tournament analysis</b></div><div className="topbarActions"><span className="signedInUser">{authUser?.username||"Signed in"} · {authUser?.role||"User"}</span><button className="iconButton logoutButton" onClick={logout} title="Sign out"><LogOut size={16}/><span>Sign out</span></button><button className="iconButton themeToggle" onClick={()=>setTheme(current=>current==="dark"?"light":"dark")} title={theme==="dark"?"Switch to light theme":"Switch to dark theme"} aria-label={theme==="dark"?"Switch to light theme":"Switch to dark theme"}>{theme==="dark"?<Sun size={16}/>:<Moon size={16}/>}<span>{theme==="dark"?"Light mode":"Dark mode"}</span></button><button className="iconButton" onClick={load} title="Refresh tournaments"><RefreshCw size={16}/></button></div></header>
      <section className="page">
        <div className="heading"><div><div className="eyebrow">GOLF DATA WORKSPACE</div><h1>Tournament analysis</h1><p>Import a leaderboard, normalize player data and calculate tournament markets.</p></div><div className="liveTag"><span/> LOCAL WORKSPACE</div></div>
        <section className="importCard">
          <div className="cardTitle"><div className="titleIcon"><Link2 size={18}/></div><div><h2>Import tournament</h2><p>Paste a public leaderboard URL from DP World Tour, PGA Tour or Flashscore.</p></div></div>
          <form onSubmit={importUrl} className="importForm">
            <div className="field"><label>TOURNAMENT URL</label><input required type="url" placeholder="https://www.europeantour.com/.../leaderboard" value={url} onChange={e=>setUrl(e.target.value)}/></div>
            <div className="field nameField"><label>DISPLAY NAME <span>OPTIONAL</span></label><input placeholder="Tournament name" value={name} onChange={e=>setName(e.target.value)}/></div>
            <button className="primary" disabled={busy}>{busy?<Loader2 className="spin" size={17}/>:<Plus size={17}/>} Import URL</button>
          </form>
          <details className="sportradarPanel">
            <summary><span>Import with Sportradar API</span><small>Requires your own API key configured on the backend</small></summary>
            <div className="importForm srForm">
              <div className="field"><label>TOUR</label><select value={srTour} onChange={e=>{setSrTour(e.target.value);setSrSchedule([]);setSrScheduleLoaded(false);setSrTournamentId("");}}><option value="pga">PGA Tour</option><option value="euro">DP World Tour</option></select></div>
              <div className="field"><label>SEASON YEAR</label><input type="number" min="2010" max="2100" value={srYear} onChange={e=>{setSrYear(e.target.value);setSrSchedule([]);setSrScheduleLoaded(false);setSrTournamentId("");}}/></div>
              <button className="outline scheduleBtn" disabled={busy} onClick={loadSportradarSchedule}>{busy?<Loader2 className="spin" size={15}/>:<RefreshCw size={15}/>} Load schedule</button>
            </div>
            {srScheduleLoaded&&<div className="schedulePicker">
              <div className="field"><label>SELECT TOURNAMENT · {srSchedule.length} FOUND</label>
                <select value={srTournamentId} onChange={e=>setSrTournamentId(e.target.value)}>
                  <option value="">Choose tournament…</option>
                  {srSchedule.map(item=><option key={item.id} value={item.id}>{item.name}{item.startDate?` · ${item.startDate}`:""}{item.country?` · ${item.country}`:""}</option>)}
                </select>
              </div>
              {srSchedule.find(x=>x.id===srTournamentId)&&<div className="scheduleMeta">
                <span>{srSchedule.find(x=>x.id===srTournamentId)?.status||"Status unknown"}</span>
                <span>{srSchedule.find(x=>x.id===srTournamentId)?.venue||"Venue not supplied"}</span>
                <span className="scheduleId">ID: {srTournamentId}</span>
              </div>}
              <button className="primary" disabled={busy||!srTournamentId} onClick={importSelectedSportradar}>{busy?<Loader2 className="spin" size={15}/>:<ArrowDownToLine size={16}/>} Import selected leaderboard</button>
            </div>}
            <p className="srHelp">Load the official Sportradar schedule, choose a tournament, then import its leaderboard. No manual UUID lookup required.</p>
          </details>
          {message&&<div className="notice">{message}</div>}
        </section>
        {selected&&detail?<>
          <div className="tournamentHeader"><div><div className="eyebrow">{detail.source} · {detail.status}</div><h2>{detail.name}</h2><a href={detail.sourceUrl} target="_blank" rel="noreferrer">{detail.sourceUrl}</a></div><div className="headerActions"><label className="uploadBtn"><Upload size={16}/> Import CSV<input type="file" accept=".csv,text/csv" hidden onChange={e=>uploadCsv(e.target.files?.[0])}/></label><button className="outline" onClick={()=>openTournament(selected)}><RefreshCw size={15}/> Recalculate</button></div></div>
          <div className="stats">
            <div className="stat"><Users/><span>PLAYERS</span><b>{players.length}</b></div>
            <div className="stat"><Calculator/><span>MARKETS</span><b>19</b></div>
            <div className="stat"><Trophy/><span>WINNER</span><b>{calc?.leaderAfterEveryRoundAndWinner?.Winner?.map((p:any)=>p.name).join(", ")||"—"}</b></div>
            <div className="stat playoff"><Flag/><span>PLAY-OFF</span><label><input type="checkbox" checked={!!detail.isPlayoff} onChange={e=>togglePlayoff(e.target.checked)}/> {detail.isPlayoff?"Yes":"No"}</label></div>
          </div>
          <div className="tabs"><button className={tab==="leaderboard"?"selected":""} onClick={()=>setTab("leaderboard")}>Leaderboard</button><button className={tab==="markets"?"selected":""} onClick={()=>setTab("markets")}>Calculated markets</button></div>
          {tab==="leaderboard"?<div className="tableCard"><div className="tableHeading"><div><h3>Leaderboard</h3><p>Normalized tournament player data</p></div><span>{players.length} PLAYERS</span></div><div className="tableWrap"><table><thead><tr><th>POS</th><th>PLAYER</th><th>COUNTRY</th><th>R1</th><th>R2</th><th>R3</th><th>R4</th><th>TOTAL</th><th>STATUS</th></tr></thead><tbody>{players.map((p,i)=><tr key={p.id}><td>{p.position??i+1}</td><td className="player">{p.name}</td><td>{p.countryCode||"—"}</td><td>{p.round1??"—"}</td><td>{p.round2??"—"}</td><td>{p.round3??"—"}</td><td>{p.round4??"—"}</td><td className="total">{p.total??"—"}</td><td><span className="status">{p.status}</span></td></tr>)}</tbody></table>{players.length===0&&<div className="empty">No leaderboard rows were extracted. Import a CSV leaderboard to continue.</div>}</div></div>:<Markets calc={calc}/>}
        </>:<div className="emptyState"><div className="emptyIcon"><FileSpreadsheet size={30}/></div><h2>No tournament selected</h2><p>Import a leaderboard URL above, or select a saved tournament from the sidebar.</p><div className="quickLinks"><span>Supported source targets</span><b>DP World Tour</b><b>PGA Tour</b><b>Flashscore</b></div></div>}
        <footer>Golf Parser · Data quality matters. Verify imported scores before using calculations.</footer>
      </section>
    </main>
  </div>;
}

function Markets({calc}: {calc:any}) {
  if(!calc)return <div className="empty">Import a completed leaderboard to calculate markets.</div>;
  const sections = [
    ["Leader after rounds", <div className="roundGrid">{calc.leaderAfterRounds?.map((r:any)=><div className="round" key={r.round}><span>AFTER ROUND {r.round}</span>{r.leaders.map((p:any)=><b key={p.name}>{p.name}</b>)}</div>)}</div>],
    ["Top finish", <div className="marketGrid">{[5,10,20,30].map(n=><div className="market" key={n}><b>TOURNAMENT TOP {n}</b>{calc.topFinishes?.[`top${n}`]?.qualifiedPlayers?.map((p:any)=><div className="marketRow" key={p.name}><span>{p.place}. {p.name}</span><strong>{p.coefficient.toFixed(2)}</strong></div>)}</div>)}</div>],
    ["First round top finish", <div className="marketGrid">{[5,10,20].map(n=><div className="market" key={n}><b>ROUND 1 · TOP {n}</b>{calc.firstRoundTopFinishes?.[`top${n}`]?.qualifiedPlayers?.length?calc.firstRoundTopFinishes[`top${n}`].qualifiedPlayers.map((p:any)=><div className="marketRow" key={p.name}><span>{p.place}. {p.name}</span><strong>{p.coefficient.toFixed(2)}</strong></div>):<small>No Round 1 scores available</small>}</div>)}</div>],
    ["Make / Miss Cut", <div className="marketGrid"><div className="market"><b>MADE CUT · {calc.cut?.madeCutCount??0}</b>{calc.cut?.madeCut?.length?calc.cut.madeCut.map((p:any)=><div className="marketRow" key={p.name}><span>{p.position??"—"}. {p.name}</span><strong>{p.total??p.status}</strong></div>):<small>No confirmed made-cut players</small>}</div><div className="market"><b>MISSED CUT · {calc.cut?.missedCutCount??0}</b>{calc.cut?.missedCut?.length?calc.cut.missedCut.map((p:any)=><div className="marketRow" key={p.name}><span>{p.position??"—"}. {p.name}</span><strong>{p.total??p.status}</strong></div>):<small>No missed-cut players identified</small>}</div></div>],
    ["Nationality leaders", <div className="marketGrid">{Object.entries(calc.nationalityLeaders||{}).map(([key,val]:any)=><div className="market" key={key}><b>{key.replace(/([A-Z])/g," $1").toUpperCase()}</b>{val.players?.length?val.players.map((p:any)=><div className="marketRow" key={p.name}><span>{p.name}</span><strong>{p.total}</strong></div>):<small>No eligible players</small>}</div>)}</div>],
    ["Winner & margin", <div className="marketGrid"><div className="market"><b>DUAL FORECAST</b>{calc.dualForecast?.map((p:any,i:number)=><div className="marketRow" key={i}><span>{p.winner} + {p.second}</span><strong>Pair</strong></div>)}</div><div className="market"><b>WINNING MARGIN</b><h2>{calc.winningMargin}</h2><small>Stroke difference or playoff result</small></div><div className="market"><b>WINNER NATIONALITY</b>{calc.nationalityOfWinner?.map((p:any)=><div className="marketRow" key={p.name}><span>{p.name}</span><strong>{p.country}</strong></div>)}</div></div>]
  ];
  return <div className="markets">{sections.map(([title,body]:any)=><section className="marketSection" key={title}><h3>{title}</h3>{body}</section>)}</div>;
}


function LoginScreen({onLogin,theme}:{onLogin:(data:any)=>void;theme:"dark"|"light"}) {
  const [username,setUsername]=useState("");
  const [password,setPassword]=useState("");
  const [error,setError]=useState("");
  const [busy,setBusy]=useState(false);

  useEffect(()=>{document.documentElement.dataset.theme=theme;},[theme]);

  async function submit(e:React.FormEvent) {
    e.preventDefault(); setBusy(true); setError("");
    try {
      const response=await fetch(`${API}/auth/login`,{
        method:"POST",
        headers:{"Content-Type":"application/json"},
        body:JSON.stringify({username,password})
      });
      const data=await response.json();
      if(!response.ok) throw new Error(data.message||"Login failed.");
      onLogin(data);
    } catch(err:any) {
      setError(err.message||"Unable to sign in. Check that the API is running.");
    } finally {setBusy(false);}
  }

  return <main className="loginPage">
    <form className="loginCard" onSubmit={submit}>
      <div className="loginBrand"><div className="brandIcon"><Flag size={22}/></div><div><b>Golf Parser</b><small>PRIVATE WORKSPACE</small></div></div>
      <div className="loginEyebrow">RESTRICTED ACCESS</div>
      <h1>Welcome back</h1>
      <p>Sign in with the credentials assigned by your administrator.</p>
      <label className="loginField"><span>USERNAME</span><input autoComplete="username" value={username} onChange={e=>setUsername(e.target.value)} required autoFocus placeholder="Enter your username"/></label>
      <label className="loginField"><span>PASSWORD</span><input type="password" autoComplete="current-password" value={password} onChange={e=>setPassword(e.target.value)} required placeholder="Enter your password"/></label>
      {error&&<div className="loginError">{error}</div>}
      <button className="primary loginSubmit" disabled={busy}>{busy?<Loader2 className="spin" size={16}/>:null}Sign in</button>
      <div className="loginFoot">Access is managed by your administrator. Public registration is disabled.</div>
    </form>
  </main>;
}
