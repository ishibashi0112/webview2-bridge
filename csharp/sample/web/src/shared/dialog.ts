/**
 * 確認と知らせのダイアログ。ブラウザ標準の <dialog> だけで書いてあり、React の外からも呼べる。
 * window.confirm と alert は、見出しにホスト名が出て、ボタンの文字も選べないので使わない。
 */

/** 確かめてから進む。okLabel を押したときだけ true。最初は［キャンセル］が選ばれていて、Enter で誤って進まない */
export async function confirmDialog(message: string, okLabel: string): Promise<boolean> {
  return (await show(message, [button(okLabel, "ok"), button("キャンセル", "", "secondary")])) === "ok";
}

/** 知らせて、閉じるのを待つ */
export async function noticeDialog(message: string): Promise<void> {
  await show(message, [button("閉じる", "")]);
}

/** 押したボタンの value を返す。Esc で閉じたら空文字。最後のボタンを最初に選んでおく */
function show(message: string, buttons: HTMLButtonElement[]): Promise<string> {
  const text = document.createElement("p");
  text.id = "dialog-message";
  text.textContent = message;
  const actions = document.createElement("div");
  actions.className = "actions";
  actions.append(...buttons);
  buttons.at(-1)!.autofocus = true;
  const form = document.createElement("form");
  form.method = "dialog"; // ボタンを押すと、その value を返して閉じる
  form.append(text, actions);
  const dialog = document.createElement("dialog");
  dialog.setAttribute("aria-labelledby", text.id);
  dialog.append(form);
  document.body.append(dialog);

  return new Promise((resolve) => {
    dialog.addEventListener("close", () => {
      dialog.remove();
      resolve(dialog.returnValue);
    });
    dialog.showModal();
  });
}

function button(label: string, value: string, className = ""): HTMLButtonElement {
  const element = document.createElement("button");
  element.textContent = label;
  element.value = value;
  element.className = className;
  element.dataset["testid"] = value ? `dialog-${value}` : "dialog-close";
  return element;
}
