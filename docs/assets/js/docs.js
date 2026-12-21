"use strict";

const menu = document.querySelector("#menu");
const sidebar = document.querySelector("#sidebar");
const backdrop = document.querySelector(".sidebar-backdrop");
const input = document.querySelector(".search-input");
const results = document.querySelector(".search-results");
const toc = document.querySelector(".toc-list");
const nav = [...sidebar.querySelectorAll(".nav-link")];

function setMenu(open) {
  menu.setAttribute("aria-expanded", String(open));
  sidebar.classList.toggle("open", open);
  backdrop.classList.toggle("open", open);
  if (open) (sidebar.querySelector(".active") || nav[0]).focus();
}

menu.onclick = () => setMenu(!sidebar.classList.contains("open"));
backdrop.onclick = () => setMenu(false);
sidebar.onclick = event => {
  if (event.target.closest("a")) setMenu(false);
};

// A GitHub Pages site published from /docs cannot serve files above its root.
if (location.hostname.endsWith(".github.io")) {
  for (const link of document.querySelectorAll('a[href^="../"]')) {
    const path = link.getAttribute("href").slice(3);
    const route = link.hasAttribute("download") ? "raw" : "blob";
    link.href = `https://github.com/hitmanptz/Tools-Actions/${route}/HEAD/${path}`;
  }
}

// Each heading owns the text up to the next heading, including code and tables.
const entries = [...document.querySelectorAll("main h1, main h2, main h3")].map(heading => {
  const section = heading.closest("section");
  const id = heading.id || section.id;
  const title = heading.textContent;
  let body = "";
  for (let el = heading.nextElementSibling; el && !el.matches("h3"); el = el.nextElementSibling) {
    body += " " + el.textContent;
  }
  const group = section.querySelector("h1,h2").textContent;
  return { heading, section, id, title, group, text: `${group} ${title} ${body}`.toLowerCase() };
});

function anchor(entry) {
  const link = document.createElement("a");
  link.href = "#" + entry.id;
  link.textContent = entry.title;
  return link;
}

let active;
function trackSection() {
  const end = window.innerHeight + window.scrollY >= document.documentElement.scrollHeight - 2;
  const entry = entries.filter(item => end || item.heading.getBoundingClientRect().top <= 110).pop() || entries[0];
  if (active === entry) return;
  if (active?.section !== entry.section) {
    toc.replaceChildren();
    for (const item of entries.filter(item => item.section === entry.section)) {
      const row = document.createElement("li");
      row.append(anchor(item));
      toc.append(row);
    }
  }
  active = entry;
  const primary = nav.some(link => link.hash === "#" + entry.id) ? entry.id : entry.section.id;
  for (const link of [...nav, ...toc.querySelectorAll("a")]) {
    const selected = link.hash === "#" + (link.closest("nav") ? primary : entry.id);
    link.classList.toggle("active", selected);
    if (selected) link.setAttribute("aria-current", "location");
    else link.removeAttribute("aria-current");
  }
}

window.addEventListener("scroll", trackSection, { passive: true });
window.addEventListener("resize", trackSection);
window.addEventListener("load", trackSection);
trackSection();

function search() {
  const query = input.value.toLowerCase().trim();
  results.replaceChildren();
  results.classList.toggle("open", Boolean(query));
  if (!query) return;
  const words = query.split(/\s+/);
  const matches = entries.filter(item => words.every(word => item.text.includes(word)))
    .sort((a, b) => Number(b.title.toLowerCase().includes(query)) - Number(a.title.toLowerCase().includes(query)));
  for (const entry of matches) {
    const link = anchor(entry);
    link.className = "search-result-item";
    if (entry.group !== entry.title) {
      const meta = document.createElement("span");
      meta.className = "search-result-meta";
      meta.textContent = entry.group;
      link.append(meta);
    }
    results.append(link);
  }
  if (!matches.length) results.textContent = "No matching sections.";
}

input.onfocus = input.oninput = search;
document.addEventListener("click", event => {
  if (event.target !== input) results.classList.remove("open");
});
document.addEventListener("keydown", event => {
  if (event.key === "/" && event.target !== input && !event.ctrlKey && !event.metaKey) {
    event.preventDefault();
    setMenu(false);
    input.focus();
    input.select();
  } else if (event.key === "Escape") {
    results.classList.remove("open");
    if (sidebar.classList.contains("open")) menu.focus();
    setMenu(false);
  } else if (event.key === "Enter" && event.target === input && results.classList.contains("open")) {
    results.querySelector("a")?.click();
    input.blur();
  }
});

for (const pre of document.querySelectorAll("pre[data-label]")) {
  const block = document.createElement("div");
  block.className = "code-block";
  const header = document.createElement("div");
  header.className = "code-header";
  const button = document.createElement("button");
  button.className = "copy-btn";
  button.setAttribute("aria-label", `Copy ${pre.dataset.label}`);
  button.textContent = "Copy";
  button.onclick = async () => {
    try {
      await navigator.clipboard.writeText(pre.textContent);
      button.textContent = "Copied";
    } catch {
      window.getSelection().selectAllChildren(pre);
      button.textContent = "Selected";
    }
    setTimeout(() => { button.textContent = "Copy"; }, 1800);
  };
  header.append(pre.dataset.label, button);
  pre.before(block);
  block.append(header, pre);
}
