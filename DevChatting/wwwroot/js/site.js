

const username = sessionStorage.getItem("username") || "";
const groupName = sessionStorage.getItem("groupName") || "";
const messageArea = document.getElementById("messageArea");
const toastContainer = document.getElementById("toastContainer") || document.body;
const notifySound = document.getElementById("notifySound");
const messageInput = document.getElementById("message-input");

const connection = new signalR.HubConnectionBuilder()
    .withUrl(`/chatHub?group=${groupName}`)
    .build();

connection.on("ReceiveMessage", msg => {
    const isOwn = msg.user === username;
    const div = document.createElement("div");
    div.className = `mb-2 d-flex ${isOwn ? "own" : "other"}`;
    div.setAttribute("data-id", msg.id || Date.now());

    let html = `
        <div class="message-bubble shadow-sm" style="background:${isOwn ? '#dcf8c6' : 'white'}">
            <div class="fw-bold small text-muted">${msg.user}</div>
            ${msg.replyToText ? `<div class="border-start ps-2 border-primary small text-muted mb-1"><em>Reply:</em> ${msg.replyToText}</div>` : ''}
            <div class="message-text">${msg.text}</div>`;

    if (msg.filePath) {
        const ext = msg.fileName?.split('.').pop().toLowerCase();
        if (["jpg", "jpeg", "png", "gif"].includes(ext)) {
            html += `<img src="${msg.filePath}" class="img-fluid rounded mt-2" style="max-height:200px" />`;
        } else {
            html += `<div class="mt-2">📎 <a href="${msg.filePath}" download class="text-primary">${msg.fileName}</a></div>`;
        }
    }

    html += `<div class="text-end small text-muted">${msg.timestamp}</div></div>`;
    div.innerHTML = html;
    messageArea?.appendChild(div);
    messageArea.scrollTop = messageArea.scrollHeight;

    if (!isOwn && notifySound) {
        notifySound.play();
        showToast(`${msg.user} says: ${msg.text}`);
    }
});

connection.on("UpdateOnlineUsers", users => {
    const ul = document.getElementById("onlineUsers");
    if (ul) {
        ul.innerHTML = "";
        users.forEach(u => {
            const li = document.createElement("li");
            li.className = "list-group-item";
            li.textContent = u;
            ul.appendChild(li);
        });
    }
});

connection.on("UserTyping", user => {
    const typing = document.getElementById("typingIndicator");
    if (typing) {
        typing.innerText = `${user} is typing...`;
        typing.classList.remove("d-none");
        clearTimeout(window._typingTimeout);
        window._typingTimeout = setTimeout(() => typing.classList.add("d-none"), 2000);
    }
});

connection.on("MessageDeleted", msg => {
    const messageBubbles = document.querySelectorAll(`[data-id='${msg.id}']`);
    messageBubbles.forEach(bubble => {
        bubble.innerHTML = `<div class="text-muted fst-italic">${msg.replacementText}</div>`;
    });
});

connection.on("MessageEdited", msg => {
    const bubble = document.querySelector(`[data-id='${msg.id}'] .message-text`);
    if (bubble) {
        bubble.innerText = msg.updatedText;
    }
});

con.on("MessagePinned", data => {
    const pinnedList = document.getElementById("pinnedMessages");
    const li = document.createElement("li");
    li.className = "list-group-item";
    li.innerHTML = `<strong>${data.username}:</strong> ${data.text}`;
    pinnedList.appendChild(li);
});
con.on("MessageUnpinned", id => {
    const pinnedList = document.getElementById("pinnedMessages");
    const items = pinnedList.querySelectorAll("li");
    items.forEach(li => {
        if (li.textContent.includes(id)) li.remove();
    });
    if (pinnedList.children.length === 0) {
        pinnedList.innerHTML = `<li class="list-group-item">No pinned messages yet.</li>`;
    }
});



function editMessage(id) {
    const bubble = document.querySelector(`[data-id='${id}']`);
    const textEl = bubble.querySelector(".message-text");
    const originalText = textEl.innerText.replace(" (edited)", "");

    const input = document.createElement("input");
    input.className = "form-control form-control-sm mb-1";
    input.value = originalText;

    const saveBtn = document.createElement("button");
    saveBtn.className = "btn btn-sm btn-warning mb-1";
    saveBtn.innerText = "Save";

    const cancelBtn = document.createElement("button");
    cancelBtn.className = "btn btn-sm btn-secondary mb-1 ms-1";
    cancelBtn.innerText = "Cancel";

    const controls = document.createElement("div");
    controls.className = "d-flex gap-1";
    controls.append(saveBtn, cancelBtn);

    const container = textEl.parentNode;
    container.replaceChild(input, textEl);
    container.appendChild(controls);

    saveBtn.onclick = () => {
        const newText = input.value.trim();
        if (newText.length > 0) {
            connection.invoke("EditMessage", id, newText);
        }
        cleanup();
    };

    cancelBtn.onclick = () => {
        container.replaceChild(textEl, input);
        controls.remove();
    };

    function cleanup() {
        container.replaceChild(textEl, input);
        controls.remove();
    }
}

connection.start().then(() => {
    if (groupName) connection.invoke("JoinGroup", groupName);
}).catch(console.error);

document.getElementById("message-input")?.addEventListener("input", () => {
    connection.invoke("Typing", groupName, username);
});

function setReply(id, text) {
    document.getElementById("replyPreview")?.classList.remove("d-none");
    document.getElementById("replyText").innerText = text;
    document.getElementById("replyToId").value = id;
}

function cancelReply() {
    document.getElementById("replyPreview")?.classList.add("d-none");
    document.getElementById("replyToId").value = "";
}

function showToast(message, type = "success") {
    const toast = document.createElement("div");
    toast.className = `toast show align-items-center text-white bg-${type} border-0 mb-2`;
    toast.innerHTML = `
        <div class="d-flex">
            <div class="toast-body">${message}</div>
            <button type="button" class="btn-close btn-close-white me-2 m-auto" data-bs-dismiss="toast"></button>
        </div>`;
    toastContainer.appendChild(toast);
    setTimeout(() => toast.remove(), 4000);
}

function deleteMessage(id) {
    if (confirm("Are you sure you want to delete this message?")) {
        connection.invoke("DeleteMessage", id).catch(console.error);
    }
}

// ✅ Theme toggle shared across layout and JS
function toggleTheme() {
    const themeLink = document.getElementById("themeStylesheet");
    if (!themeLink) return;

    const current = themeLink.getAttribute("href");
    const newTheme = current.includes("dark") ? "light" : "dark";
    themeLink.setAttribute("href", `/css/${newTheme}-theme.css`);
    localStorage.setItem("theme", newTheme);
    console.log("Theme switched to:", newTheme);
}

window.addEventListener("DOMContentLoaded", () => {
    const themeLink = document.getElementById("themeStylesheet");
    if (!themeLink) return;

    const savedTheme = localStorage.getItem("theme") || "dark";
    themeLink.setAttribute("href", `/css/${savedTheme}-theme.css`);
    console.log("🎨 Loaded theme:", savedTheme);
});

// Emoji picker
const emojiBtn = document.getElementById("emoji-button");
if (emojiBtn && messageInput && window.EmojiButton) {
    const picker = new EmojiButton();
    picker.on("emoji", emoji => messageInput.value += emoji);
    emojiBtn.addEventListener("click", () => picker.togglePicker(emojiBtn));
}
// Pin message functionality

function pinMessage(id) {
    con.invoke("PinMessage", id).catch(console.error);
}
function unpinMessage(id) {
    con.invoke("UnpinMessage", id).catch(console.error);
}

