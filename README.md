<img src="imagens/icone.png" width="96" alt="Ícone do Fumê">

# Fumê

Escurece a tela do Windows com o mesmo efeito "fumê" que os sites usam atrás de avisos e banners. Também tem filtros de luz e texturas.

![Painel do Fumê sobre uma paisagem: metade normal, metade escurecida](imagens/capa.png)

## Baixar

Na página de [Releases](../../releases/latest):

- **Instalar-Fume-v1.4.exe**: instala com atalhos e pode ser removido pelo Windows. Não pede senha de administrador.
- **Fume-v1.4-sem-instalar.zip**: extraia a pasta e abra o `Fume.exe`.

Feito para Windows 10 e 11 de 64 bits.

O programa não tem assinatura digital, então o Windows pode avisar que o fornecedor é desconhecido. O código está todo aqui, e você pode gerar o programa no seu próprio computador.

## O que ele faz

- Escurecimento de 0 a 90%, na barra ou digitando o número
- Filtros de luz prontos e cor à sua escolha
- Texturas prontas ou uma imagem sua, com força ajustável
- Prévia com o antes e o depois, que pode ser escondida
- Opção de iniciar com o Windows, que vem ligada e pode ser desmarcada no painel
- Botão para voltar ao padrão

Os filtros são uma película colorida sobre a tela. Eles não substituem a Luz Noturna do Windows.

## Atalhos

| Teclas | Ação |
|---|---|
| `Ctrl+Alt+F` | Liga e desliga |
| `Ctrl+Alt+Page Up` | Escurece mais |
| `Ctrl+Alt+Page Down` | Clareia |

## Gerar o programa

Baixe o código e abra o `compilar.bat`. Ele usa o compilador que já vem no Windows e cria o `Fume.exe`.

O instalador é feito com o [NSIS](https://nsis.sourceforge.io): depois de gerar o `Fume.exe`, compile o `instalador.nsi`.
