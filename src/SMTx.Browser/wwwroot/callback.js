// EVE's sign-in page comes back here. This tells the app in the other tab, which knows whether it asked, and what to say to the player in their language.
const address = location.href;
history.replaceState(null, '', location.pathname); // the code in the address is nothing for the history of the browser
const channel = new BroadcastChannel('smtx-sign-in');
channel.onmessage = message => {
  if (typeof message.data?.text === 'string') {
    document.getElementById('text').textContent = message.data.text;
    window.close(); // some browsers do not let a page do that
  }
};
channel.postMessage({ address });
