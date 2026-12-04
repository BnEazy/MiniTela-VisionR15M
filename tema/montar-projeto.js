"use strict";

const fs = require("node:fs");
const path = require("node:path");

const [input, layoutPath, output] = process.argv.slice(2);
const readJson = file => JSON.parse(fs.readFileSync(file, "utf8").replace(/^\uFEFF/, ""));
const clone = value => JSON.parse(JSON.stringify(value));

const project = readJson(path.join(input, "data.json"));
const layout = readJson(layoutPath);
const pageTemplate = project.pageList[0];
const canvasTemplate = project.pageList[4].canvasList[0];
const subTemplate = canvasTemplate.subCanvasList[0];
const widgets = project.pageList.flatMap(page => page.canvasList || [])
    .flatMap(canvas => canvas.subCanvasList).flatMap(sub => sub.widgetList);
const textTemplate = widgets.find(widget => widget.tag === "notification_1_content");
const batteryTemplate = widgets.find(widget => widget.tag === "Battery_Percent");
const gifTemplate = widgets.find(widget => widget.subType === "MyGIF");
const slideTemplate = widgets.find(widget => widget.subType === "MySlide" && widget.tag === "Battery_Type");
const tagTemplate = project.tagList.find(tag => tag.indexOfRegister === 1141);
const fontes = {
    compacto: widgets.find(widget => widget.tag === "Wifi_SSID"),
    hora: widgets.find(widget => widget.tag === "dateHour"),
    cidade: widgets.find(widget => widget.tag === "city"),
    temperatura: widgets.find(widget => widget.tag === "currentTemp")
};
const propriedadesDeFonte = ["fontFamily", "fontSize", "fontBold", "fontItalic", "fontUnderline",
    "fontRange", "alphaType", "fullFont", "enableSpacing", "spacing", "halfSpacing"];

const projectId = "25f12ccee51242cc9b183a40";
const resource = file => "/project/" + projectId + "/resources/" + file;
const originalTags = project.tagList;
const systemPages = project.sysPageNum > 0
    ? project.pageList.slice(-project.sysPageNum).map(clone)
    : [];
project.projectId = projectId;
project.name = "Painel MiniTela";
project.author = "MiniTela-R15M";
project.customWidgets = [];
project.resourceList = [];
project.tagList = originalTags.filter(tag => tag.indexOfRegister >= 1 && tag.indexOfRegister <= 30);
const declared = new Map();
const fonts = new Set();

function declare(register, name, length, initial = 0) {
    if (declared.has(register)) {
        if (declared.get(register) !== name) throw new Error("Registro com nomes divergentes: " + register);
        return;
    }
    declared.set(register, name);
    const known = originalTags.find(tag => tag.indexOfRegister === register || tag._indexOfRegister === register);
    const tag = clone(known || tagTemplate);
    Object.assign(tag, {
        name, showName: { zh: name, en: name }, register: true,
        indexOfRegister: register, valueType: length === 0 ? 0 : 1,
        stringNum: length || 32, initValue: length === 0 ? initial : [], store: false,
    });
    delete tag._indexOfRegister;
    project.tagList.push(tag);
}

function requireImage(file) {
    const full = path.join(output, file);
    const image = fs.readFileSync(full);
    if (image.toString("hex", 0, 8) !== "89504e470d0a1a0a") throw new Error("Imagem PNG inválida: " + file);
    return image;
}

function cssColor(hexColor) {
    if (!/^#[0-9a-f]{6}$/i.test(hexColor)) throw new Error("Cor inválida do campo: " + hexColor);
    const rgb = hexColor.slice(1).match(/../g).map(channel => parseInt(channel, 16));
    return "rgba(" + rgb.join(",") + ",1)";
}

function resourceEntry(file, name) {
    return { name, id: file, src: resource(file), type: "image/png", size: requireImage(file).length,
        progress: "100%", index: project.resourceList.length };
}

function addSelector(sub, index, register, tag, box, files) {
    declare(register, tag, 0);
    const [left, top, width, height] = box;
    const widget = clone(slideTemplate);
    const order = sub.widgetList.length;
    Object.assign(widget, { id: index + ".0.0." + order, name: tag, tag,
        wId: order, zIndex: order + 1, refID: String(10 + index * 20 + order) });
    delete widget.$$hashKey;
    Object.assign(widget.info, { left, top, width, height, absoluteLeft: left, absoluteTop: top });
    const texturas = widget.texList[0];
    texturas.currentSliceIdx = 0;
    texturas.slices = files.map((image, frame) => {
        if (!project.resourceList.some(entry => entry.id === image))
            project.resourceList.push(resourceEntry(image, tag));
        return { imgName: tag + " " + frame, name: { en: "Image", zh: "图片" },
            id: image, color: "rgba(0,0,0,0)", imgSrc: resource(image),
            originSrc: resource(image), onlyColor: false };
    });
    fonts.add(path.win32.basename(widget.originFont.src));
    sub.widgetList.push(widget);
}


project.pageList = layout.paginas.map((plan, index) => {
    const page = clone(pageTemplate);
    const canvas = clone(canvasTemplate);
    const sub = clone(subTemplate);
    const bg = "r-" + index + "-0.png";
    const image = requireImage(bg);
    if (image.readUInt32BE(16) !== 240 || image.readUInt32BE(20) !== 240)
        throw new Error("Página fora de 240 × 240: " + plan.nome);

    Object.assign(page, { id: String(index), name: plan.nomeNoProjeto || plan.nome, backgroundImage: resource(bg),
        originBackgroundImage: resource(bg), canvasList: [canvas], actions: [], originActions: [],
        linkedAllWidgets: [] });
    project.resourceList.push(resourceEntry(bg, plan.nome));
    Object.assign(canvas, { id: index + ".0", name: "Conteudo", refID: String(index), tag: "",
        animations: [], x: 0, y: 0, w: 240, h: 240, subCanvasList: [sub], curSubCanvasIdx: 0 });
    Object.assign(sub, { id: index + ".0.0", name: "Conteudo", backgroundImage: "" });
    Object.assign(sub.info, { contentWidth: 240, contentHeight: 240, scrollEnable: false });

    sub.widgetList = plan.campos.map((field, i) => {
        const [register, tag, max, x, y, w, height] = field;
        if (x < 0 || y < 0 || x + w > 240 || y + height > 240)
            throw new Error("Campo fora da página: " + tag);
        declare(register, tag, max);
        const widget = clone(tag === "bateria" ? batteryTemplate : textTemplate);
        Object.assign(widget, {
            id: index + ".0.0." + i, name: tag, tag, refID: String(10 + index * 20 + i),
            wId: i, zIndex: i + 1,
        });
        delete widget.$hashKey;
        if (field[9]) {
            const fonte = fontes[field[9]];
            if (!fonte || !fonte.originFont) throw new Error("Fonte indisponível: " + field[9]);
            widget.originFont = clone(fonte.originFont);
            for (const propriedade of propriedadesDeFonte) {
                if (Object.prototype.hasOwnProperty.call(fonte.info, propriedade))
                    widget.info[propriedade] = fonte.info[propriedade];
            }
        }
        Object.assign(widget.info, {
            left: x, top: y, width: w, height,
            absoluteLeft: x, absoluteTop: y,
            text: tag === "bateria" ? "0%" : " ",
            fontColor: cssColor(field[8] || "#0C1C26"), align: field[11] || "left",
        });
        if ((plan.cd || plan.semana || plan.histograma) && field[11] === "center") widget.info.mode = "0";
        const bgName = "r-" + index + "-0-0-" + i + "-0.png";
        const slice = widget.texList[0].slices[0];
        Object.assign(slice, { imgSrc: resource(bgName), originSrc: resource(bgName), onlyColor: true,
            color: "rgba(0,0,0,0)" });
        project.resourceList.push(resourceEntry(bgName, tag));
        fonts.add(path.win32.basename(widget.originFont.src));
        return widget;
    });
    if (plan.notas) {
        // As versões anteriores do app limpam o campo antigo antes de escrever a nota.
        declare(1144, "avisoNome", 36);
        Object.assign(sub.widgetList[0].info, { mode: "1", verticalAlign: "top", lineSpacing: 5 });
    }
    if (plan.cd) {
        const gifFile = "cd-" + index + ".gif";
        const bytes = fs.readFileSync(path.join(output, gifFile));
        if (!/^GIF8[79]a$/.test(bytes.toString("ascii", 0, 6)))
            throw new Error("GIF do CD inválido: " + gifFile);

        project.resourceList.push({ name: "Disco", id: gifFile, src: resource(gifFile),
            type: "image/gif", size: bytes.length, progress: "100%", index: project.resourceList.length });
        const gif = clone(gifTemplate);
        const order = sub.widgetList.length;
        Object.assign(gif, { id: index + ".0.0." + order, name: "Disco",
            wId: order, zIndex: order + 1, refID: String(10 + index * 20 + order) });
        delete gif.$$hashKey;
        Object.assign(gif.info, { width: 104, height: 104, left: 68, top: 46,
            absoluteLeft: 68, absoluteTop: 46, src: "/" + gifFile, delay: plan.cd.intervalo,
            delays: Array(plan.cd.quadros).fill(plan.cd.intervalo) });
        gif.texList[0].slices = gif.info.delays.map((_, frame) => {
            const image = "cd-" + index + "-" + frame + ".png";
            project.resourceList.push(resourceEntry(image, "Disco"));
            return { color: "rgba(0,0,0,0)", imgSrc: resource(image),
                originSrc: resource(gifFile + "_" + frame), onlyColor: false };
        });
        sub.widgetList.push(gif);
        addSelector(sub, index, 2003, "reproducao", [68, 46, 104, 104],
            ["cd-" + index + "-0.png", "cd-" + index + "-transparente.png"]);
    }
    if (plan.progresso) {
        const { registro, nome, x, y, largura, altura, etapas } = plan.progresso;
        const files = Array.from({ length: etapas + 1 }, (_, frame) => "progresso-" + index + "-" + frame + ".png");
        addSelector(sub, index, registro, nome, [x, y, largura, altura], files);
    }
    if (plan.iconesClima) {
        const files = Array.from({ length: 6 }, (_, frame) => "clima-" + index + "-" + frame + ".png");
        for (const [register, tag, x, y, width, height] of plan.iconesClima)
            addSelector(sub, index, register, tag, [x, y, width, height], files);
    }
    if (plan.histograma) {
        const { x, y, largura, altura, passo, primeiroRegistro, amostras } = plan.histograma;
        const files = Array.from({ length: 11 }, (_, level) => "desempenho-" + index + "-" + level + ".png");
        declare(2119, "versaoDesempenho", 0, 0x4D540007);
        for (let posicao = 0; posicao < amostras.length; posicao++) {
            addSelector(sub, index, primeiroRegistro + posicao, "cpuHistorico" + (posicao + 1),
                [x + passo * posicao, y, largura, altura], files);
        }
    }
    return page;
});

for (const reserved of systemPages) {
    reserved.id = String(project.pageList.length);
    project.pageList.push(reserved);
}

// Registradores que o executável 0.2 usa ao publicar mídia e previsão.
for (const tag of [[1101,"duracaoFaixa",0],[1102,"posicaoFaixa",0],[2003,"reproducao",0],
    [1119,"climaAmanha",32],[1124,"climaDepois",32]]) declare(...tag);

for (const name of fonts) fs.copyFileSync(path.join(input, name), path.join(output, name));
fs.writeFileSync(path.join(output, "data.json"), JSON.stringify(project, null, 2), "utf8");
console.log("Projeto verificado: " + layout.paginas.length + " páginas do painel, " + systemPages.length + " reservadas e " + declared.size + " registradores de conteúdo.");
